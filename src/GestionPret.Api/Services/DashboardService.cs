using GestionPret.Domain.Applications;
using GestionPret.Domain.Scoring;
using GestionPret.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GestionPret.Api.Services;

public sealed record CountByKey(string Key, int Count);

public sealed record MonthActivity(string Month, int Submitted, int Approved, int Refused, decimal ApprovedAmount);

public sealed record DashboardResponse(
    int Submitted, int Pending, int Approved, int Refused,
    decimal ApprovalRate, decimal ApprovedAmount, double MedianDaysToDecision, int Overrides,
    IReadOnlyList<CountByKey> ByStatus, IReadOnlyList<CountByKey> ScoreBuckets, IReadOnlyList<MonthActivity> Monthly);

public sealed class DashboardService(AppDbContext db, TimeProvider clock)
{
    private sealed record Row(
        LoanStatus Status, decimal Amount, DateTimeOffset? SubmittedAt, DateTimeOffset? DecidedAt, bool IsOverride, ScoreResult? Evaluation);

    /// <summary>
    /// Aggregates in memory: fine for thousands of files. Beyond that this belongs in SQL views or a
    /// warehouse.
    /// </summary>
    public async Task<DashboardResponse> GetAsync(CancellationToken cancellationToken)
    {
        var rows = await db.LoanApplications.AsNoTracking()
            .Where(a => a.SubmittedAt != null && a.Status != LoanStatus.Withdrawn)
            .Select(a => new Row(a.Status, a.Amount, a.SubmittedAt, a.DecidedAt, a.IsOverride, a.Evaluation))
            .ToListAsync(cancellationToken);

        var approved = rows.Where(r => r.Status == LoanStatus.Approved).ToList();
        var refused = rows.Count(r => r.Status == LoanStatus.Refused);
        var decided = approved.Count + refused;
        var days = rows.Where(r => r.DecidedAt != null)
            .Select(r => (r.DecidedAt!.Value - r.SubmittedAt!.Value).TotalDays).Order().ToList();

        var thisMonth = clock.GetUtcNow();
        var monthly = Enumerable.Range(0, 12)
            .Select(i => thisMonth.AddMonths(i - 11))
            .Select(m =>
            {
                bool InMonth(DateTimeOffset? at) => at?.Year == m.Year && at?.Month == m.Month;
                var approvals = approved.Where(r => InMonth(r.DecidedAt)).ToList();
                return new MonthActivity($"{m.Year}-{m.Month:00}",
                    rows.Count(r => InMonth(r.SubmittedAt)),
                    approvals.Count,
                    rows.Count(r => r.Status == LoanStatus.Refused && InMonth(r.DecidedAt)),
                    approvals.Sum(r => r.Amount));
            })
            .ToList();

        var buckets = Enumerable.Range(0, 5)
            .Select(i => new CountByKey($"{i * 20}-{(i == 4 ? 100 : (i * 20) + 19)}",
                rows.Count(r => r.Evaluation != null && Math.Min(r.Evaluation.Score / 20, 4) == i)))
            .ToList();

        return new DashboardResponse(
            rows.Count,
            rows.Count - decided,
            approved.Count,
            refused,
            decided == 0 ? 0 : Math.Round((decimal)approved.Count / decided, 4),
            approved.Sum(r => r.Amount),
            days.Count == 0 ? 0 : Math.Round((days[(days.Count - 1) / 2] + days[days.Count / 2]) / 2, 1),
            rows.Count(r => r.IsOverride),
            rows.GroupBy(r => r.Status).OrderBy(g => g.Key).Select(g => new CountByKey(g.Key.ToString(), g.Count())).ToList(),
            buckets,
            monthly);
    }
}
