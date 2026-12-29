namespace GestionPret.Domain.Applications;

/// <summary>What the applicant declares.</summary>
public sealed record LoanDetails(
    LoanProduct Product,
    decimal Amount,
    int TermMonths,
    string Purpose,
    decimal AnnualGrossIncome,
    decimal MonthlyHousingCost,
    decimal MonthlyDebtPayments,
    EmploymentStatus EmploymentStatus,
    int EmploymentMonths);

/// <summary>What the (simulated) credit bureau returns at submission.</summary>
public sealed record CreditReport(int CreditScore, int LatePayments);
