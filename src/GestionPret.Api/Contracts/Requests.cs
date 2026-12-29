using System.ComponentModel.DataAnnotations;
using GestionPret.Domain.Applications;
using GestionPret.Domain.Scoring;

namespace GestionPret.Api.Contracts;

public sealed record LoginRequest(
    [Required, EmailAddress, StringLength(100)] string Email,
    [Required, StringLength(100)] string Password);

public sealed record RegisterRequest(
    [Required, EmailAddress, StringLength(100)] string Email,
    [Required, StringLength(100, MinimumLength = 2)] string FullName,
    [Required, StringLength(100, MinimumLength = 12)] string Password);

public sealed record LoanDetailsRequest(
    [Required] LoanProduct? Product,
    [Range(1_000, 150_000)] decimal Amount,
    [Range(6, 120)] int TermMonths,
    [Required, StringLength(500, MinimumLength = 3)] string Purpose,
    [Range(1, 10_000_000)] decimal AnnualGrossIncome,
    [Range(0, 100_000)] decimal MonthlyHousingCost,
    [Range(0, 100_000)] decimal MonthlyDebtPayments,
    [Required] EmploymentStatus? EmploymentStatus,
    [Range(0, 720)] int EmploymentMonths)
{
    public LoanDetails ToDomain() => new(
        Product!.Value, Amount, TermMonths, Purpose, AnnualGrossIncome, MonthlyHousingCost,
        MonthlyDebtPayments, EmploymentStatus!.Value, EmploymentMonths);
}

public sealed record UpdateDraftRequest(uint Version, [Required] LoanDetailsRequest Details);

/// <summary>Version is the one the user was looking at: stale screens are rejected.</summary>
public sealed record VersionRequest(uint Version);

public sealed record JudgementRequest(uint Version, bool Approve, [Required, StringLength(2000)] string Comment);

public sealed record ReturnRequest(uint Version, [Required, StringLength(2000)] string Comment);

public sealed record NewPolicyRequest(
    [Required] ScoringPolicyDefinition Definition,
    [Required, StringLength(500, MinimumLength = 10)] string ChangeNote);

public sealed record PolicyImpactRequest([Required] ScoringPolicyDefinition Definition);

public sealed record SetRolesRequest([Required, MinLength(1)] string[] Roles);

public sealed class PageQuery
{
    [Range(1, 100_000)] public int Page { get; set; } = 1;
    [Range(1, 100)] public int PageSize { get; set; } = 20;
}
