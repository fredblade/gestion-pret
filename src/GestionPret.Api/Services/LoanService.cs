using GestionPret.Api.Auth;
using GestionPret.Domain;
using GestionPret.Domain.Applications;
using GestionPret.Domain.Scoring;
using GestionPret.Infrastructure.Credit;
using GestionPret.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GestionPret.Api.Services;

/// <summary>Loads a file, applies one domain action and saves it together with its audit line.</summary>
public sealed class LoanService(AppDbContext db, AuditTrail audit, ICreditBureau bureau, TimeProvider clock, ILogger<LoanService> logger)
{
    /// <summary>Files the actor may read: their own, and for loan staff every file that left draft.</summary>
    public IQueryable<LoanApplication> Visible(Actor actor)
    {
        var staff = actor.IsLoanStaff();
        return db.LoanApplications.Where(a => a.ApplicantId == actor.Id || (staff && a.Status != LoanStatus.Draft));
    }

    /// <summary>Null when the file does not exist or is not visible: both look the same to the caller.</summary>
    public Task<LoanApplication?> FindAsync(Guid id, Actor actor, CancellationToken cancellationToken) =>
        Visible(actor).SingleOrDefaultAsync(a => a.Id == id, cancellationToken);

    public async Task<LoanApplication> CreateAsync(Actor actor, LoanDetails details, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var sequence = await db.Database
            .SqlQuery<long>($"SELECT nextval('loan_number_seq') AS \"Value\"")
            .SingleAsync(cancellationToken);
        var application = LoanApplication.CreateDraft($"PR-{now.Year}-{sequence:000000}", actor, details, now);
        db.LoanApplications.Add(application);
        await SaveAsync(application, actor, "created", null, null, cancellationToken);
        return application;
    }

    public Task<LoanApplication?> UpdateDraftAsync(Guid id, uint version, Actor actor, LoanDetails details, CancellationToken cancellationToken) =>
        ChangeAsync(id, version, actor, "updated", a =>
        {
            a.UpdateDraft(actor, details, clock.GetUtcNow());
            return Task.FromResult<object?>(details);
        }, cancellationToken);

    public Task<LoanApplication?> SubmitAsync(Guid id, uint version, Actor actor, CancellationToken cancellationToken) =>
        ChangeAsync(id, version, actor, "submitted", async a =>
        {
            var policy = await db.ScoringPolicies.AsNoTracking().OrderByDescending(p => p.Version).FirstAsync(cancellationToken);
            var report = bureau.GetReport(a.ApplicantId);
            var details = new LoanDetails(a.Product, a.Amount, a.TermMonths, a.Purpose, a.AnnualGrossIncome,
                a.MonthlyHousingCost, a.MonthlyDebtPayments, a.EmploymentStatus, a.EmploymentMonths);
            var evaluation = ScoringEngine.Evaluate(details, report, policy.Definition, policy.Version);
            a.Submit(actor, report, evaluation, clock.GetUtcNow());
            return new { evaluation.Score, evaluation.Recommendation, evaluation.PolicyVersion };
        }, cancellationToken);

    public Task<LoanApplication?> WithdrawAsync(Guid id, uint version, Actor actor, CancellationToken cancellationToken) =>
        ChangeAsync(id, version, actor, "withdrawn", a =>
        {
            a.Withdraw(actor, clock.GetUtcNow());
            return Task.FromResult<object?>(null);
        }, cancellationToken);

    public Task<LoanApplication?> StartReviewAsync(Guid id, uint version, Actor actor, CancellationToken cancellationToken) =>
        ChangeAsync(id, version, actor, "review_started", a =>
        {
            a.StartReview(actor, clock.GetUtcNow());
            return Task.FromResult<object?>(null);
        }, cancellationToken);

    public Task<LoanApplication?> RecommendAsync(Guid id, uint version, Actor actor, bool approve, string comment, CancellationToken cancellationToken) =>
        ChangeAsync(id, version, actor, "recommended", a =>
        {
            a.Recommend(actor, approve, comment, clock.GetUtcNow());
            return Task.FromResult<object?>(new { approve, comment });
        }, cancellationToken);

    public Task<LoanApplication?> DecideAsync(Guid id, uint version, Actor actor, bool approve, string comment, CancellationToken cancellationToken) =>
        ChangeAsync(id, version, actor, approve ? "approved" : "refused", a =>
        {
            a.Decide(actor, approve, comment, clock.GetUtcNow());
            return Task.FromResult<object?>(new { a.IsOverride, comment });
        }, cancellationToken);

    public Task<LoanApplication?> ReturnAsync(Guid id, uint version, Actor actor, string comment, CancellationToken cancellationToken) =>
        ChangeAsync(id, version, actor, "returned", a =>
        {
            a.ReturnToAnalyst(actor, comment, clock.GetUtcNow());
            return Task.FromResult<object?>(new { comment });
        }, cancellationToken);

    private async Task<LoanApplication?> ChangeAsync(
        Guid id, uint version, Actor actor, string action,
        Func<LoanApplication, Task<object?>> apply, CancellationToken cancellationToken)
    {
        var application = await FindAsync(id, actor, cancellationToken);
        if (application is null)
        {
            return null;
        }

        if (application.Version != version)
        {
            throw new DbUpdateConcurrencyException("The file changed since it was read.");
        }

        var from = application.Status;
        var details = await apply(application);
        await SaveAsync(application, actor, action, from, details, cancellationToken);
        return application;
    }

    private async Task SaveAsync(LoanApplication application, Actor actor, string action, LoanStatus? from, object? details, CancellationToken cancellationToken)
    {
        await audit.RecordAsync(application.Id.ToString(), actor, action, clock.GetUtcNow(),
            from?.ToString(), application.Status.ToString(), details, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Loan {LoanNumber} {Action} by {ActorId}: {Status}",
            application.Number, action, actor.Id, application.Status);
    }
}
