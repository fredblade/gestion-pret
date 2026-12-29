using System.Globalization;
using GestionPret.Domain.Applications;

namespace GestionPret.Domain.Scoring;

/// <summary>Pure function: same file, same policy, same result. No model, no hidden weighting.</summary>
public static class ScoringEngine
{
    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-CA");

    public static ScoreResult Evaluate(LoanDetails details, CreditReport report, ScoringPolicyDefinition policy, int policyVersion)
    {
        var rate = policy.AnnualRates[details.Product];
        var payment = LoanMath.MonthlyPayment(details.Amount, rate, details.TermMonths);
        var rules = policy.Rules.Select(rule => Apply(rule, Measure(rule.Metric, details, report, payment))).ToList();

        var score = (int)Math.Round(100m * rules.Sum(r => r.Points) / rules.Sum(r => r.MaxPoints), MidpointRounding.AwayFromZero);
        var recommendation = rules.Any(r => r.Knockout) || score < policy.ReviewAt
            ? ScoreRecommendation.Refuse
            : score >= policy.ApproveAt ? ScoreRecommendation.Approve : ScoreRecommendation.ManualReview;

        return new ScoreResult(policyVersion, score, recommendation, payment, rate, policy.ApproveAt, policy.ReviewAt, rules);
    }

    private static decimal Measure(ScoringMetric metric, LoanDetails details, CreditReport report, decimal payment)
    {
        var monthlyIncome = details.AnnualGrossIncome / 12;
        var obligations = details.MonthlyHousingCost + details.MonthlyDebtPayments + payment;
        var value = metric switch
        {
            ScoringMetric.TotalDebtRatio => obligations / monthlyIncome,
            ScoringMetric.HousingRatio => details.MonthlyHousingCost / monthlyIncome,
            ScoringMetric.LoanToIncome => details.Amount / details.AnnualGrossIncome,
            ScoringMetric.ResidualMonthlyIncome => monthlyIncome - obligations,
            ScoringMetric.EmploymentMonths => details.EmploymentMonths,
            ScoringMetric.CreditScore => report.CreditScore,
            ScoringMetric.LatePayments => report.LatePayments,
            _ => throw new ArgumentOutOfRangeException(nameof(metric)),
        };
        return Math.Round(value, 4);
    }

    private static RuleResult Apply(ScoringRule rule, decimal value)
    {
        var index = 0;
        while (rule.Bands[index].UpTo is { } bound && value >= bound)
        {
            index++;
        }

        var band = rule.Bands[index];
        var lower = index == 0 ? null : rule.Bands[index - 1].UpTo;
        return new RuleResult(rule.Code, rule.Label, value, Format(rule.Metric, value),
            Describe(rule.Metric, lower, band.UpTo), band.Points, rule.MaxPoints, band.Knockout);
    }

    private static string Describe(ScoringMetric metric, decimal? lower, decimal? upper) => (lower, upper) switch
    {
        (null, null) => "toutes les valeurs",
        (null, { } high) => $"moins de {Format(metric, high)}",
        ({ } low, null) => $"{Format(metric, low)} et plus",
        ({ } low, { } high) => $"de {Format(metric, low)} à moins de {Format(metric, high)}",
    };

    private static string Format(ScoringMetric metric, decimal value) => metric switch
    {
        ScoringMetric.TotalDebtRatio or ScoringMetric.HousingRatio or ScoringMetric.LoanToIncome =>
            (value * 100).ToString("0.#", French) + " %",
        ScoringMetric.ResidualMonthlyIncome => value.ToString("N0", French) + " $",
        ScoringMetric.EmploymentMonths => value.ToString("0", French) + " mois",
        _ => value.ToString("0", French),
    };
}
