using GestionPret.Domain;
using GestionPret.Domain.Applications;
using GestionPret.Domain.Scoring;

namespace GestionPret.UnitTests;

internal static class Fixtures
{
    public static readonly DateTimeOffset Now = new(2026, 3, 15, 14, 30, 0, TimeSpan.Zero);

    public static readonly Actor Applicant = Person(Roles.Applicant);
    public static readonly Actor Analyst = Person(Roles.Analyst);
    public static readonly Actor Manager = Person(Roles.Manager);

    public static Actor Person(params string[] roles) => new(Guid.NewGuid(), string.Join("+", roles), roles);

    /// <summary>A comfortable file: scores 100 with the default policy and a good credit report.</summary>
    public static LoanDetails Details(
        decimal amount = 20_000, decimal income = 90_000, decimal housing = 1_500, decimal debts = 200,
        int employmentMonths = 60, int term = 60) =>
        new(LoanProduct.Auto, amount, term, "Achat d'un véhicule", income, housing, debts, EmploymentStatus.Permanent, employmentMonths);

    public static ScoreResult Evaluate(LoanDetails details, int creditScore = 760, int late = 0) =>
        ScoringEngine.Evaluate(details, new CreditReport(creditScore, late), ScoringPolicyDefinition.Default(), 1);

    public static LoanApplication Draft(Actor? applicant = null) =>
        LoanApplication.CreateDraft("PR-2026-000001", applicant ?? Applicant, Details(), Now);

    /// <summary>A file walked to the requested state through the real actions.</summary>
    public static LoanApplication At(LoanStatus status, int creditScore = 760, Actor? applicant = null, Actor? analyst = null)
    {
        applicant ??= Applicant;
        analyst ??= Analyst;
        var application = Draft(applicant);
        if (status == LoanStatus.Draft)
        {
            return application;
        }

        application.Submit(applicant, new CreditReport(creditScore, 0), Evaluate(Details(), creditScore), Now);
        if (status == LoanStatus.Submitted)
        {
            return application;
        }

        application.StartReview(analyst, Now);
        if (status == LoanStatus.UnderReview)
        {
            return application;
        }

        var approve = application.Evaluation!.Recommendation != ScoreRecommendation.Refuse;
        application.Recommend(analyst, approve, "Analyse complétée, pièces vérifiées.", Now);
        return application;
    }
}
