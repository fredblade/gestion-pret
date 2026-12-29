using GestionPret.Api.Auth;
using GestionPret.Api.Contracts;
using GestionPret.Api.Services;
using GestionPret.Domain;
using GestionPret.Domain.Applications;
using GestionPret.Domain.Auditing;
using GestionPret.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GestionPret.Api.Controllers;

[Route("api/applications")]
[Authorize(Roles = $"{Roles.Applicant},{Roles.Analyst},{Roles.Manager}")]
public sealed class ApplicationsController(LoanService loans, AppDbContext db) : ApiController
{
    [HttpGet]
    public async Task<PagedResponse<ApplicationSummary>> List(
        [FromQuery] PageQuery page, [FromQuery] LoanStatus? status, [FromQuery] LoanProduct? product,
        [FromQuery] string? search, [FromQuery] bool mine, [FromQuery] string sort = "-createdAt",
        CancellationToken cancellationToken = default)
    {
        var actor = CurrentActor;
        var query = loans.Visible(actor).AsNoTracking();
        if (mine)
        {
            query = query.Where(a => a.ApplicantId == actor.Id);
        }

        if (status is not null)
        {
            query = query.Where(a => a.Status == status);
        }

        if (product is not null)
        {
            query = query.Where(a => a.Product == product);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var pattern = $"%{search.Trim().Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_")}%";
            query = query.Where(a => EF.Functions.ILike(a.Number, pattern, @"\") || EF.Functions.ILike(a.ApplicantName, pattern, @"\"));
        }

        // Unknown sort values fall back to the default; Id breaks ties so pages are stable.
        var ordered = sort switch
        {
            "createdAt" => query.OrderBy(a => a.CreatedAt),
            "submittedAt" => query.OrderBy(a => a.SubmittedAt),
            "amount" => query.OrderBy(a => a.Amount),
            "-amount" => query.OrderByDescending(a => a.Amount),
            _ => query.OrderByDescending(a => a.CreatedAt),
        };
        return await PageAsync(ordered.ThenBy(a => a.Id), page, a => a.ToSummary(actor), cancellationToken);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApplicationDetail>> Get(Guid id, CancellationToken cancellationToken) =>
        Respond(await loans.FindAsync(id, CurrentActor, cancellationToken));

    [HttpPost, Authorize(Roles = Roles.Applicant)]
    [ProducesResponseType<ApplicationDetail>(201)]
    public async Task<ActionResult<ApplicationDetail>> Create(LoanDetailsRequest request, CancellationToken cancellationToken)
    {
        var application = await loans.CreateAsync(CurrentActor, request.ToDomain(), cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = application.Id }, application.ToDetail(CurrentActor));
    }

    [HttpPut("{id:guid}"), Authorize(Roles = Roles.Applicant)]
    public async Task<ActionResult<ApplicationDetail>> Update(Guid id, UpdateDraftRequest request, CancellationToken cancellationToken) =>
        Respond(await loans.UpdateDraftAsync(id, request.Version, CurrentActor, request.Details.ToDomain(), cancellationToken));

    [HttpPost("{id:guid}/submit")]
    public async Task<ActionResult<ApplicationDetail>> Submit(Guid id, VersionRequest request, CancellationToken cancellationToken) =>
        Respond(await loans.SubmitAsync(id, request.Version, CurrentActor, cancellationToken));

    [HttpPost("{id:guid}/withdraw")]
    public async Task<ActionResult<ApplicationDetail>> Withdraw(Guid id, VersionRequest request, CancellationToken cancellationToken) =>
        Respond(await loans.WithdrawAsync(id, request.Version, CurrentActor, cancellationToken));

    // Role and separation-of-duties checks for the actions below live in the domain state machine.
    [HttpPost("{id:guid}/start-review")]
    public async Task<ActionResult<ApplicationDetail>> StartReview(Guid id, VersionRequest request, CancellationToken cancellationToken) =>
        Respond(await loans.StartReviewAsync(id, request.Version, CurrentActor, cancellationToken));

    [HttpPost("{id:guid}/recommendation")]
    public async Task<ActionResult<ApplicationDetail>> Recommend(Guid id, JudgementRequest request, CancellationToken cancellationToken) =>
        Respond(await loans.RecommendAsync(id, request.Version, CurrentActor, request.Approve, request.Comment, cancellationToken));

    [HttpPost("{id:guid}/decision")]
    public async Task<ActionResult<ApplicationDetail>> Decide(Guid id, JudgementRequest request, CancellationToken cancellationToken) =>
        Respond(await loans.DecideAsync(id, request.Version, CurrentActor, request.Approve, request.Comment, cancellationToken));

    [HttpPost("{id:guid}/return")]
    public async Task<ActionResult<ApplicationDetail>> Return(Guid id, ReturnRequest request, CancellationToken cancellationToken) =>
        Respond(await loans.ReturnAsync(id, request.Version, CurrentActor, request.Comment, cancellationToken));

    [HttpGet("{id:guid}/audit"), Authorize(Roles = $"{Roles.Analyst},{Roles.Manager}")]
    public async Task<ActionResult<AuditResponse>> Audit(Guid id, CancellationToken cancellationToken)
    {
        var application = await loans.FindAsync(id, CurrentActor, cancellationToken);
        if (application is null || application.ApplicantId == CurrentActor.Id)
        {
            return NotFound();
        }

        var streamId = id.ToString();
        var entries = await db.AuditEntries.AsNoTracking()
            .Where(e => e.StreamId == streamId).OrderBy(e => e.Sequence).ToListAsync(cancellationToken);
        return new AuditResponse(AuditEntry.IsChainValid(entries), entries
            .Select(e => new AuditLine(e.Sequence, e.At, e.ActorName, e.Action, e.FromStatus, e.ToStatus, e.Details, e.Hash))
            .ToList());
    }

    private ActionResult<ApplicationDetail> Respond(LoanApplication? application) =>
        application is null ? NotFound() : application.ToDetail(CurrentActor);
}
