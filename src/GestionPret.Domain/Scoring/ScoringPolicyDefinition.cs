using GestionPret.Domain.Applications;

namespace GestionPret.Domain.Scoring;

public enum ScoringMetric
{
    TotalDebtRatio,
    HousingRatio,
    LoanToIncome,
    ResidualMonthlyIncome,
    EmploymentMonths,
    CreditScore,
    LatePayments,
}

/// <summary>A band covers values below <see cref="UpTo"/> and at or above the previous band's bound.</summary>
public sealed record ScoreBand(decimal? UpTo, int Points, bool Knockout = false);

public sealed record ScoringRule(string Code, string Label, ScoringMetric Metric, IReadOnlyList<ScoreBand> Bands)
{
    public int MaxPoints => Bands.Max(band => band.Points);
}

/// <summary>The configurable part of the engine: stored as JSON, one immutable row per version.</summary>
public sealed record ScoringPolicyDefinition(
    IReadOnlyDictionary<LoanProduct, decimal> AnnualRates,
    IReadOnlyList<ScoringRule> Rules,
    int ApproveAt,
    int ReviewAt)
{
    public IReadOnlyList<string> Validate()
    {
        var errors = new List<string>();
        if (ReviewAt < 0 || ApproveAt > 100 || ReviewAt > ApproveAt)
        {
            errors.Add("Les seuils doivent respecter 0 ≤ examen ≤ approbation ≤ 100.");
        }

        foreach (var product in Enum.GetValues<LoanProduct>())
        {
            if (!AnnualRates.TryGetValue(product, out var rate) || rate is < 0 or > 0.35m)
            {
                errors.Add($"Le taux annuel du produit {product} doit être entre 0 et 0,35.");
            }
        }

        if (Rules.Count == 0)
        {
            errors.Add("La politique doit contenir au moins une règle.");
        }

        if (Rules.Select(rule => rule.Code).Distinct().Count() != Rules.Count)
        {
            errors.Add("Les codes de règle doivent être uniques.");
        }

        foreach (var rule in Rules)
        {
            var bounds = rule.Bands.SkipLast(1).Select(band => band.UpTo).ToList();
            var ascending = bounds.All(bound => bound is not null)
                && bounds.Zip(bounds.Skip(1)).All(pair => pair.First < pair.Second);
            if (rule.Bands.Count == 0 || rule.Bands[^1].UpTo is not null || !ascending)
            {
                errors.Add($"Règle {rule.Code} : les bornes doivent être croissantes et la dernière tranche sans borne.");
            }
            else if (rule.Bands.Any(band => band.Points < 0) || rule.MaxPoints == 0)
            {
                errors.Add($"Règle {rule.Code} : les points doivent être positifs, avec au moins une tranche non nulle.");
            }
        }

        return errors;
    }

    public static ScoringPolicyDefinition Default() => new(
        new Dictionary<LoanProduct, decimal>
        {
            [LoanProduct.Personal] = 0.099m,
            [LoanProduct.Auto] = 0.074m,
            [LoanProduct.Renovation] = 0.084m,
        },
        [
            new("ATD", "Ratio d'amortissement total de la dette (ATD)", ScoringMetric.TotalDebtRatio,
                [new(0.30m, 30), new(0.37m, 22), new(0.44m, 10), new(0.50m, 0), new(null, 0, Knockout: true)]),
            new("ABD", "Ratio d'amortissement brut de la dette (logement)", ScoringMetric.HousingRatio,
                [new(0.28m, 10), new(0.35m, 6), new(null, 0)]),
            new("COTE", "Cote de crédit", ScoringMetric.CreditScore,
                [new(560m, 0, Knockout: true), new(650m, 8), new(720m, 18), new(null, 25)]),
            new("RETARDS", "Paiements en retard (24 mois)", ScoringMetric.LatePayments,
                [new(1m, 10), new(3m, 4), new(null, 0)]),
            new("EMPLOI", "Ancienneté en emploi (mois)", ScoringMetric.EmploymentMonths,
                [new(6m, 0), new(24m, 6), new(null, 10)]),
            new("MONTANT", "Montant demandé / revenu annuel", ScoringMetric.LoanToIncome,
                [new(0.35m, 8), new(0.75m, 5), new(null, 0)]),
            new("RESIDUEL", "Revenu mensuel disponible après les dettes ($)", ScoringMetric.ResidualMonthlyIncome,
                [new(1200m, 0), new(2000m, 4), new(null, 7)]),
        ],
        ApproveAt: 72,
        ReviewAt: 50);
}
