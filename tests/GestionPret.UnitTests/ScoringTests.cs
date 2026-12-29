using GestionPret.Domain.Applications;
using GestionPret.Domain.Scoring;
using static GestionPret.UnitTests.Fixtures;

namespace GestionPret.UnitTests;

public class ScoringTests
{
    [Theory]
    [InlineData(10_000, 0.06, 24, 443.21)]
    [InlineData(20_000, 0.074, 60, 399.81)]
    [InlineData(12_000, 0, 12, 1_000)]
    public void Monthly_payment_matches_the_amortisation_formula(int principal, double rate, int months, double expected) =>
        Assert.Equal((decimal)expected, LoanMath.MonthlyPayment(principal, (decimal)rate, months));

    [Fact]
    public void A_comfortable_file_is_recommended_for_approval()
    {
        var result = Evaluate(Details());

        Assert.Equal(100, result.Score);
        Assert.Equal(ScoreRecommendation.Approve, result.Recommendation);
        Assert.False(result.HasKnockout);
    }

    [Fact]
    public void Every_rule_is_explained_and_the_total_adds_up()
    {
        var result = Evaluate(Details(income: 60_000, debts: 500), creditScore: 660, late: 1);

        Assert.Equal(ScoringPolicyDefinition.Default().Rules.Count, result.Rules.Count);
        Assert.All(result.Rules, rule => Assert.False(string.IsNullOrWhiteSpace(rule.Band)));
        var expected = (int)Math.Round(100m * result.Rules.Sum(r => r.Points) / result.Rules.Sum(r => r.MaxPoints), MidpointRounding.AwayFromZero);
        Assert.Equal(expected, result.Score);
    }

    [Fact]
    public void Excessive_debt_knocks_the_file_out_whatever_the_rest_says()
    {
        var result = Evaluate(Details(income: 40_000, housing: 1_500, debts: 400));

        Assert.Equal(ScoreRecommendation.Refuse, result.Recommendation);
        Assert.True(result.Rules.Single(r => r.Code == "ATD").Knockout);
    }

    [Theory]
    [InlineData(559, 0, true)]
    [InlineData(560, 8, false)]
    [InlineData(719, 18, false)]
    [InlineData(720, 25, false)]
    public void Band_bounds_are_inclusive_below_and_exclusive_above(int creditScore, int points, bool knockout)
    {
        var rule = Evaluate(Details(), creditScore).Rules.Single(r => r.Code == "COTE");

        Assert.Equal(points, rule.Points);
        Assert.Equal(knockout, rule.Knockout);
    }

    [Fact]
    public void Changing_the_policy_changes_the_outcome()
    {
        var strict = ScoringPolicyDefinition.Default() with { ApproveAt = 100, ReviewAt = 99 };
        var details = Details(income: 60_000, debts: 500);
        var report = new CreditReport(690, 0);

        var standard = ScoringEngine.Evaluate(details, report, ScoringPolicyDefinition.Default(), 1);
        var tightened = ScoringEngine.Evaluate(details, report, strict, 2);

        Assert.NotEqual(ScoreRecommendation.Refuse, standard.Recommendation);
        Assert.Equal(ScoreRecommendation.Refuse, tightened.Recommendation);
    }

    [Fact]
    public void The_default_policy_is_valid() => Assert.Empty(ScoringPolicyDefinition.Default().Validate());

    [Fact]
    public void Invalid_policies_are_reported()
    {
        var policy = ScoringPolicyDefinition.Default() with
        {
            ApproveAt = 40,
            ReviewAt = 60,
            AnnualRates = new Dictionary<LoanProduct, decimal> { [LoanProduct.Auto] = 2m },
            Rules = [new ScoringRule("X", "Bornes inversées", ScoringMetric.CreditScore, [new(700, 5), new(600, 2), new(null, 1)])],
        };

        var errors = policy.Validate();

        Assert.Equal(5, errors.Count);
    }
}
