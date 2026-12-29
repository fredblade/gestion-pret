namespace GestionPret.Domain.Scoring;

public enum ScoreRecommendation
{
    Approve,
    ManualReview,
    Refuse,
}

public sealed record RuleResult(
    string Code,
    string Label,
    decimal Value,
    string DisplayValue,
    string Band,
    int Points,
    int MaxPoints,
    bool Knockout);

/// <summary>Everything needed to explain a score to a person, without recomputing it.</summary>
public sealed record ScoreResult(
    int PolicyVersion,
    int Score,
    ScoreRecommendation Recommendation,
    decimal MonthlyPayment,
    decimal AnnualRate,
    int ApproveAt,
    int ReviewAt,
    IReadOnlyList<RuleResult> Rules)
{
    public bool HasKnockout => Rules.Any(rule => rule.Knockout);
}
