using GestionPret.Api.Auth;
using GestionPret.Api.Contracts;
using GestionPret.Domain;
using GestionPret.Domain.Applications;

namespace GestionPret.Api.Services;

public static class Mapping
{
    public static ApplicationSummary ToSummary(this LoanApplication a, Actor actor)
    {
        var staff = actor.IsLoanStaff() && a.ApplicantId != actor.Id;
        return new ApplicationSummary(
            a.Id, a.Number, a.ApplicantName, a.Product, a.Amount, a.TermMonths, a.Status, a.CreatedAt, a.SubmittedAt,
            staff ? a.AnalystName : null,
            staff ? a.Evaluation?.Score : null,
            staff ? a.Evaluation?.Recommendation : null);
    }

    public static ApplicationDetail ToDetail(this LoanApplication a, Actor actor)
    {
        // Nobody sees the internal assessment of their own file, staff included.
        var assessment = actor.IsLoanStaff() && a.ApplicantId != actor.Id
            ? new AssessmentResponse(a.CreditScore, a.LatePayments, a.Evaluation, a.AnalystName, a.RecommendsApproval,
                a.AnalystComment, a.DecidedByName, a.DecisionComment, a.IsOverride)
            : null;
        return new ApplicationDetail(
            a.Id, a.Number, a.ApplicantId, a.ApplicantName, a.Status, a.Product, a.Amount, a.TermMonths, a.Purpose,
            a.AnnualGrossIncome, a.MonthlyHousingCost, a.MonthlyDebtPayments, a.EmploymentStatus, a.EmploymentMonths,
            a.CreatedAt, a.SubmittedAt, a.DecidedAt, a.Version, LoanWorkflow.AllowedActions(a, actor), assessment);
    }
}
