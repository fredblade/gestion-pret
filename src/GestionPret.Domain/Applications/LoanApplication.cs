using GestionPret.Domain.Scoring;

namespace GestionPret.Domain.Applications;

public sealed class LoanApplication
{
    public const int MinimumJustificationLength = 20;

    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public string Number { get; private set; } = "";
    public Guid ApplicantId { get; private set; }
    public string ApplicantName { get; private set; } = "";
    public LoanStatus Status { get; private set; } = LoanStatus.Draft;

    public LoanProduct Product { get; private set; }
    public decimal Amount { get; private set; }
    public int TermMonths { get; private set; }
    public string Purpose { get; private set; } = "";
    public decimal AnnualGrossIncome { get; private set; }
    public decimal MonthlyHousingCost { get; private set; }
    public decimal MonthlyDebtPayments { get; private set; }
    public EmploymentStatus EmploymentStatus { get; private set; }
    public int EmploymentMonths { get; private set; }

    public int? CreditScore { get; private set; }
    public int? LatePayments { get; private set; }

    /// <summary>Snapshot of the evaluation: later policy changes do not rewrite past decisions.</summary>
    public ScoreResult? Evaluation { get; private set; }

    public Guid? AnalystId { get; private set; }
    public string? AnalystName { get; private set; }
    public bool? RecommendsApproval { get; private set; }
    public string? AnalystComment { get; private set; }

    public Guid? DecidedById { get; private set; }
    public string? DecidedByName { get; private set; }
    public string? DecisionComment { get; private set; }
    public bool IsOverride { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public DateTimeOffset? SubmittedAt { get; private set; }
    public DateTimeOffset? DecidedAt { get; private set; }

    /// <summary>Optimistic concurrency token (PostgreSQL xmin).</summary>
    public uint Version { get; private set; }

    private LoanApplication() { }

    public static LoanApplication CreateDraft(string number, Actor applicant, LoanDetails details, DateTimeOffset now)
    {
        if (!applicant.Is(Roles.Applicant))
        {
            throw new DomainException(DomainError.Forbidden, "Seul un demandeur peut créer une demande.");
        }

        var application = new LoanApplication
        {
            Number = number,
            ApplicantId = applicant.Id,
            ApplicantName = applicant.Name,
            CreatedAt = now,
        };
        application.Apply(details, now);
        return application;
    }

    public void UpdateDraft(Actor actor, LoanDetails details, DateTimeOffset now)
    {
        if (ApplicantId != actor.Id)
        {
            throw new DomainException(DomainError.Forbidden, "Seule la personne qui a fait la demande peut la modifier.");
        }

        if (Status != LoanStatus.Draft)
        {
            throw new DomainException(DomainError.InvalidTransition, "Seul un brouillon peut être modifié.");
        }

        Apply(details, now);
    }

    public Transition Submit(Actor actor, CreditReport report, ScoreResult evaluation, DateTimeOffset now)
    {
        var transition = LoanWorkflow.Authorize(this, LoanAction.Submit, actor);
        CreditScore = report.CreditScore;
        LatePayments = report.LatePayments;
        Evaluation = evaluation;
        SubmittedAt = now;
        return Move(transition, now);
    }

    public Transition Withdraw(Actor actor, DateTimeOffset now) =>
        Move(LoanWorkflow.Authorize(this, LoanAction.Withdraw, actor), now);

    public Transition StartReview(Actor actor, DateTimeOffset now)
    {
        var transition = LoanWorkflow.Authorize(this, LoanAction.StartReview, actor);
        AnalystId = actor.Id;
        AnalystName = actor.Name;
        return Move(transition, now);
    }

    public Transition Recommend(Actor actor, bool approve, string comment, DateTimeOffset now)
    {
        var transition = LoanWorkflow.Authorize(this, LoanAction.Recommend, actor);
        if (approve)
        {
            EnsureNoKnockout();
        }

        RequireJustification(comment, contradictsScore: ContradictsScore(approve));
        RecommendsApproval = approve;
        AnalystComment = comment.Trim();
        return Move(transition, now);
    }

    public Transition Decide(Actor actor, bool approve, string comment, DateTimeOffset now)
    {
        var action = approve ? LoanAction.Approve : LoanAction.Refuse;
        var transition = LoanWorkflow.Authorize(this, action, actor);
        if (approve)
        {
            EnsureNoKnockout();
        }

        var contradicts = ContradictsScore(approve);
        RequireJustification(comment, contradicts || approve != RecommendsApproval);
        IsOverride = contradicts;
        DecidedById = actor.Id;
        DecidedByName = actor.Name;
        DecisionComment = comment.Trim();
        DecidedAt = now;
        return Move(transition, now);
    }

    public Transition ReturnToAnalyst(Actor actor, string comment, DateTimeOffset now)
    {
        var transition = LoanWorkflow.Authorize(this, LoanAction.ReturnToAnalyst, actor);
        RequireJustification(comment, contradictsScore: true);
        DecisionComment = comment.Trim();
        RecommendsApproval = null;
        return Move(transition, now);
    }

    private void Apply(LoanDetails details, DateTimeOffset now)
    {
        var limit = ProductLimits.For(details.Product);
        if (details.Amount < limit.MinAmount || details.Amount > limit.MaxAmount)
        {
            throw new DomainException(DomainError.BusinessRule,
                $"Le montant doit être entre {limit.MinAmount:0} $ et {limit.MaxAmount:0} $ pour ce produit.");
        }

        if (details.TermMonths < limit.MinTermMonths || details.TermMonths > limit.MaxTermMonths)
        {
            throw new DomainException(DomainError.BusinessRule,
                $"La durée doit être entre {limit.MinTermMonths} et {limit.MaxTermMonths} mois pour ce produit.");
        }

        if (details.AnnualGrossIncome <= 0 || details.MonthlyHousingCost < 0 || details.MonthlyDebtPayments < 0 || details.EmploymentMonths < 0)
        {
            throw new DomainException(DomainError.BusinessRule, "Les montants déclarés sont invalides.");
        }

        Product = details.Product;
        Amount = details.Amount;
        TermMonths = details.TermMonths;
        Purpose = details.Purpose.Trim();
        AnnualGrossIncome = details.AnnualGrossIncome;
        MonthlyHousingCost = details.MonthlyHousingCost;
        MonthlyDebtPayments = details.MonthlyDebtPayments;
        EmploymentStatus = details.EmploymentStatus;
        EmploymentMonths = details.EmploymentMonths;
        UpdatedAt = now;
    }

    private Transition Move(Transition transition, DateTimeOffset now)
    {
        Status = transition.To;
        UpdatedAt = now;
        return transition;
    }

    private bool ContradictsScore(bool approve) => Evaluation?.Recommendation switch
    {
        ScoreRecommendation.Approve => !approve,
        ScoreRecommendation.Refuse => approve,
        _ => false,
    };

    private void EnsureNoKnockout()
    {
        if (Evaluation?.HasKnockout == true)
        {
            throw new DomainException(DomainError.BusinessRule,
                "Une règle éliminatoire s'applique : la demande ne peut pas être approuvée.");
        }
    }

    private static void RequireJustification(string comment, bool contradictsScore)
    {
        var length = comment?.Trim().Length ?? 0;
        if (length == 0 || (contradictsScore && length < MinimumJustificationLength))
        {
            throw new DomainException(DomainError.BusinessRule, contradictsScore
                ? $"Une justification d'au moins {MinimumJustificationLength} caractères est requise pour cette décision."
                : "Un commentaire est requis.");
        }
    }
}
