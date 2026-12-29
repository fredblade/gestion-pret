using GestionPret.Domain.Applications;
using GestionPret.Domain.Scoring;

namespace GestionPret.Api.Contracts;

public sealed record SessionResponse(string Token, DateTimeOffset ExpiresAt, UserResponse User);

public sealed record UserResponse(Guid Id, string Email, string FullName, IReadOnlyList<string> Roles);

public sealed record PagedResponse<T>(IReadOnlyList<T> Items, int Page, int PageSize, int Total);

public sealed record ApplicationSummary(
    Guid Id, string Number, string ApplicantName, LoanProduct Product, decimal Amount, int TermMonths,
    LoanStatus Status, DateTimeOffset CreatedAt, DateTimeOffset? SubmittedAt, string? AnalystName,
    int? Score, ScoreRecommendation? Recommendation);

/// <summary>Internal risk assessment; only sent to loan staff.</summary>
public sealed record AssessmentResponse(
    int? CreditScore, int? LatePayments, ScoreResult? Evaluation, string? AnalystName,
    bool? RecommendsApproval, string? AnalystComment, string? DecidedByName, string? DecisionComment, bool IsOverride);

public sealed record ApplicationDetail(
    Guid Id, string Number, Guid ApplicantId, string ApplicantName, LoanStatus Status,
    LoanProduct Product, decimal Amount, int TermMonths, string Purpose, decimal AnnualGrossIncome,
    decimal MonthlyHousingCost, decimal MonthlyDebtPayments, EmploymentStatus EmploymentStatus, int EmploymentMonths,
    DateTimeOffset CreatedAt, DateTimeOffset? SubmittedAt, DateTimeOffset? DecidedAt,
    uint Version, IReadOnlyList<LoanAction> AllowedActions, AssessmentResponse? Assessment);

public sealed record AuditLine(
    int Sequence, DateTimeOffset At, string ActorName, string Action, string? FromStatus, string? ToStatus,
    string Details, string Hash);

public sealed record AuditResponse(bool ChainValid, IReadOnlyList<AuditLine> Entries);

public sealed record PolicyResponse(
    int Version, ScoringPolicyDefinition Definition, string ChangeNote, string CreatedByName, DateTimeOffset CreatedAt);

public sealed record RecommendationCounts(int Approve, int ManualReview, int Refuse, decimal AverageScore);

public sealed record PolicyImpactResponse(int Applications, int Changed, RecommendationCounts Current, RecommendationCounts Proposed);
