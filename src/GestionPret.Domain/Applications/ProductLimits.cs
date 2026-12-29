namespace GestionPret.Domain.Applications;

public sealed record ProductLimit(LoanProduct Product, decimal MinAmount, decimal MaxAmount, int MinTermMonths, int MaxTermMonths);

public static class ProductLimits
{
    public static readonly IReadOnlyList<ProductLimit> All =
    [
        new(LoanProduct.Personal, 1_000m, 50_000m, 6, 60),
        new(LoanProduct.Auto, 5_000m, 100_000m, 12, 96),
        new(LoanProduct.Renovation, 5_000m, 150_000m, 12, 120),
    ];

    public static ProductLimit For(LoanProduct product) => All.Single(limit => limit.Product == product);
}
