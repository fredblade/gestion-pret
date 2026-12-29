using GestionPret.Domain;
using GestionPret.Domain.Applications;
using static GestionPret.UnitTests.Fixtures;

namespace GestionPret.UnitTests;

public class WorkflowTests
{
    private const string Comment = "Décision motivée après examen complet du dossier.";

    private static DomainError ErrorOf(Action action) => Assert.Throws<DomainException>(action).Error;

    [Fact]
    public void Happy_path_goes_from_draft_to_approved()
    {
        var application = At(LoanStatus.PendingApproval);

        application.Decide(Manager, approve: true, Comment, Now);

        Assert.Equal(LoanStatus.Approved, application.Status);
        Assert.Equal(Manager.Id, application.DecidedById);
        Assert.False(application.IsOverride);
    }

    [Fact]
    public void A_draft_cannot_be_decided()
    {
        var application = Draft();

        Assert.Equal(DomainError.InvalidTransition, ErrorOf(() => application.Decide(Manager, true, Comment, Now)));
    }

    [Theory]
    [InlineData(LoanStatus.Approved)]
    [InlineData(LoanStatus.Refused)]
    public void A_decision_is_final(LoanStatus final)
    {
        var application = At(LoanStatus.PendingApproval);
        application.Decide(Manager, final == LoanStatus.Approved, Comment, Now);

        Assert.All(Enum.GetValues<LoanAction>(), action =>
            Assert.DoesNotContain(LoanWorkflow.Transitions, t => t.From == final && t.Action == action));
        Assert.Empty(LoanWorkflow.AllowedActions(application, Manager));
    }

    [Fact]
    public void Only_the_owner_submits()
    {
        var application = Draft();
        var someoneElse = Person(Roles.Applicant);

        Assert.Equal(DomainError.Forbidden, ErrorOf(() => application.Submit(someoneElse, new(760, 0), Evaluate(Details()), Now)));
    }

    [Fact]
    public void An_analyst_cannot_review_their_own_application()
    {
        var both = Person(Roles.Applicant, Roles.Analyst);
        var application = At(LoanStatus.Submitted, applicant: both);

        Assert.Equal(DomainError.Forbidden, ErrorOf(() => application.StartReview(both, Now)));
    }

    [Fact]
    public void Another_analyst_cannot_recommend()
    {
        var application = At(LoanStatus.UnderReview);

        Assert.Equal(DomainError.Forbidden, ErrorOf(() => application.Recommend(Person(Roles.Analyst), true, Comment, Now)));
    }

    [Fact]
    public void The_recommending_analyst_cannot_also_decide_even_with_the_manager_role()
    {
        var both = Person(Roles.Analyst, Roles.Manager);
        var application = At(LoanStatus.PendingApproval, analyst: both);

        Assert.Equal(DomainError.Forbidden, ErrorOf(() => application.Decide(both, true, Comment, Now)));
    }

    [Theory]
    [InlineData(Roles.Applicant)]
    [InlineData(Roles.Analyst)]
    [InlineData(Roles.Admin)]
    public void Only_a_manager_decides(string role)
    {
        var application = At(LoanStatus.PendingApproval);

        Assert.Equal(DomainError.Forbidden, ErrorOf(() => application.Decide(Person(role), true, Comment, Now)));
    }

    [Fact]
    public void A_manager_can_send_the_file_back_to_the_analyst()
    {
        var application = At(LoanStatus.PendingApproval);

        application.ReturnToAnalyst(Manager, "Ajouter la preuve de revenu la plus récente.", Now);

        Assert.Equal(LoanStatus.UnderReview, application.Status);
        Assert.Null(application.RecommendsApproval);
    }

    [Fact]
    public void Going_against_the_score_needs_a_real_justification()
    {
        var application = At(LoanStatus.PendingApproval);

        Assert.Equal(DomainError.BusinessRule, ErrorOf(() => application.Decide(Manager, false, "Non.", Now)));

        application.Decide(Manager, false, Comment, Now);
        Assert.True(application.IsOverride);
    }

    [Fact]
    public void A_knockout_rule_blocks_approval_but_not_refusal()
    {
        var application = At(LoanStatus.PendingApproval, creditScore: 500);

        Assert.True(application.Evaluation!.HasKnockout);
        Assert.Equal(DomainError.BusinessRule, ErrorOf(() => application.Decide(Manager, true, Comment, Now)));
        application.Decide(Manager, false, Comment, Now);
        Assert.Equal(LoanStatus.Refused, application.Status);
    }

    [Fact]
    public void Allowed_actions_follow_role_and_state()
    {
        var application = At(LoanStatus.PendingApproval);

        Assert.Equal([LoanAction.Approve, LoanAction.Refuse, LoanAction.ReturnToAnalyst],
            LoanWorkflow.AllowedActions(application, Manager));
        Assert.Empty(LoanWorkflow.AllowedActions(application, Analyst));
        Assert.Empty(LoanWorkflow.AllowedActions(application, Applicant));
    }

    [Theory]
    [InlineData(999, 24)]
    [InlineData(200_000, 24)]
    [InlineData(10_000, 6)]
    [InlineData(10_000, 200)]
    public void Product_limits_are_enforced(int amount, int term)
    {
        Assert.Equal(DomainError.BusinessRule,
            ErrorOf(() => LoanApplication.CreateDraft("PR-1", Applicant, Details(amount: amount, term: term), Now)));
    }

    [Fact]
    public void A_submitted_file_can_no_longer_be_edited()
    {
        var application = At(LoanStatus.Submitted);

        Assert.Equal(DomainError.InvalidTransition, ErrorOf(() => application.UpdateDraft(Applicant, Details(), Now)));
    }
}
