namespace GestionPret.Domain.Applications;

/// <summary>Who may trigger a transition, beyond holding the role.</summary>
public enum ActorConstraint
{
    /// <summary>Only the applicant who owns the file.</summary>
    Owner,
    /// <summary>Anyone with the role, except the applicant.</summary>
    NotOwner,
    /// <summary>The analyst assigned to the file.</summary>
    AssignedAnalyst,
    /// <summary>Four eyes: neither the applicant nor the analyst who made the recommendation.</summary>
    SecondPairOfEyes,
}

public sealed record Transition(LoanStatus From, LoanAction Action, LoanStatus To, string Role, ActorConstraint Constraint);

/// <summary>The whole state machine in one table. Anything not listed here is impossible.</summary>
public static class LoanWorkflow
{
    public static readonly IReadOnlyList<Transition> Transitions =
    [
        new(LoanStatus.Draft, LoanAction.Submit, LoanStatus.Submitted, Roles.Applicant, ActorConstraint.Owner),
        new(LoanStatus.Draft, LoanAction.Withdraw, LoanStatus.Withdrawn, Roles.Applicant, ActorConstraint.Owner),
        new(LoanStatus.Submitted, LoanAction.Withdraw, LoanStatus.Withdrawn, Roles.Applicant, ActorConstraint.Owner),
        new(LoanStatus.Submitted, LoanAction.StartReview, LoanStatus.UnderReview, Roles.Analyst, ActorConstraint.NotOwner),
        new(LoanStatus.UnderReview, LoanAction.Recommend, LoanStatus.PendingApproval, Roles.Analyst, ActorConstraint.AssignedAnalyst),
        new(LoanStatus.PendingApproval, LoanAction.Approve, LoanStatus.Approved, Roles.Manager, ActorConstraint.SecondPairOfEyes),
        new(LoanStatus.PendingApproval, LoanAction.Refuse, LoanStatus.Refused, Roles.Manager, ActorConstraint.SecondPairOfEyes),
        new(LoanStatus.PendingApproval, LoanAction.ReturnToAnalyst, LoanStatus.UnderReview, Roles.Manager, ActorConstraint.SecondPairOfEyes),
    ];

    /// <summary>Returns the transition, or throws when the state or the actor does not allow it.</summary>
    public static Transition Authorize(LoanApplication application, LoanAction action, Actor actor)
    {
        var transition = Transitions.FirstOrDefault(t => t.From == application.Status && t.Action == action)
            ?? throw new DomainException(DomainError.InvalidTransition,
                "Cette action n'est pas possible dans l'état actuel de la demande.");

        var refusal = Refusal(application, transition, actor);
        return refusal is null ? transition : throw new DomainException(DomainError.Forbidden, refusal);
    }

    /// <summary>Actions the actor could perform now; drives the buttons shown by the UI.</summary>
    public static IReadOnlyList<LoanAction> AllowedActions(LoanApplication application, Actor actor) =>
        Transitions
            .Where(t => t.From == application.Status && Refusal(application, t, actor) is null)
            .Select(t => t.Action)
            .ToList();

    private static string? Refusal(LoanApplication application, Transition transition, Actor actor)
    {
        if (!actor.Is(transition.Role))
        {
            return "Votre rôle ne permet pas cette action.";
        }

        var isOwner = application.ApplicantId == actor.Id;
        return transition.Constraint switch
        {
            ActorConstraint.Owner when !isOwner => "Seule la personne qui a fait la demande peut faire cette action.",
            ActorConstraint.NotOwner when isOwner => "Vous ne pouvez pas traiter votre propre demande.",
            ActorConstraint.AssignedAnalyst when application.AnalystId != actor.Id => "Cette demande est attribuée à un autre analyste.",
            ActorConstraint.SecondPairOfEyes when isOwner => "Vous ne pouvez pas décider de votre propre demande.",
            ActorConstraint.SecondPairOfEyes when application.AnalystId == actor.Id =>
                "Séparation des tâches : la personne qui a fait la recommandation ne peut pas décider.",
            _ => null,
        };
    }
}
