using GestionPret.Api.Contracts;
using GestionPret.Domain;
using GestionPret.Domain.Applications;
using GestionPret.Domain.Scoring;
using GestionPret.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GestionPret.Api.Controllers;

[Route("api/scoring-policies")]
[Authorize(Roles = $"{Roles.Analyst},{Roles.Manager},{Roles.Admin}")]
public sealed class ScoringPoliciesController(AppDbContext db, AuditTrail audit, TimeProvider clock) : ApiController
{
    public const string AuditStream = "scoring-policy";

    [HttpGet]
    public async Task<IReadOnlyList<PolicyResponse>> List(CancellationToken cancellationToken)
    {
        var policies = await db.ScoringPolicies.AsNoTracking().OrderByDescending(p => p.Version).ToListAsync(cancellationToken);
        return policies.Select(ToResponse).ToList();
    }

    /// <summary>Publishes a new version, which applies to files submitted from now on.</summary>
    [HttpPost, Authorize(Roles = Roles.Admin)]
    [ProducesResponseType<PolicyResponse>(201), ProducesResponseType(400)]
    public async Task<ActionResult<PolicyResponse>> Publish(NewPolicyRequest request, CancellationToken cancellationToken)
    {
        if (!IsValid(request.Definition))
        {
            return ValidationProblem(ModelState);
        }

        var version = await db.ScoringPolicies.MaxAsync(p => p.Version, cancellationToken) + 1;
        var policy = new ScoringPolicy
        {
            Version = version,
            Definition = request.Definition,
            ChangeNote = request.ChangeNote,
            CreatedByName = CurrentActor.Name,
            CreatedAt = clock.GetUtcNow(),
        };
        db.ScoringPolicies.Add(policy);
        await audit.RecordAsync(AuditStream, CurrentActor, "policy_published", policy.CreatedAt,
            details: new { version, request.ChangeNote }, cancellationToken: cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return StatusCode(StatusCodes.Status201Created, ToResponse(policy));
    }

    /// <summary>What-if analysis: replays a proposed policy on every submitted file, saving nothing.</summary>
    [HttpPost("impact")]
    [ProducesResponseType<PolicyImpactResponse>(200), ProducesResponseType(400)]
    public async Task<ActionResult<PolicyImpactResponse>> Impact(PolicyImpactRequest request, CancellationToken cancellationToken)
    {
        if (!IsValid(request.Definition))
        {
            return ValidationProblem(ModelState);
        }

        var active = await db.ScoringPolicies.AsNoTracking().OrderByDescending(p => p.Version).FirstAsync(cancellationToken);
        var files = await db.LoanApplications.AsNoTracking()
            .Where(a => a.CreditScore != null && a.LatePayments != null).ToListAsync(cancellationToken);
        var pairs = files.Select(a =>
        {
            var details = new LoanDetails(a.Product, a.Amount, a.TermMonths, a.Purpose, a.AnnualGrossIncome,
                a.MonthlyHousingCost, a.MonthlyDebtPayments, a.EmploymentStatus, a.EmploymentMonths);
            var report = new CreditReport(a.CreditScore!.Value, a.LatePayments!.Value);
            return (Current: ScoringEngine.Evaluate(details, report, active.Definition, active.Version),
                Proposed: ScoringEngine.Evaluate(details, report, request.Definition, active.Version + 1));
        }).ToList();

        return new PolicyImpactResponse(
            pairs.Count,
            pairs.Count(p => p.Current.Recommendation != p.Proposed.Recommendation),
            Count(pairs.Select(p => p.Current).ToList()),
            Count(pairs.Select(p => p.Proposed).ToList()));
    }

    private bool IsValid(ScoringPolicyDefinition definition)
    {
        foreach (var error in definition.Validate())
        {
            ModelState.AddModelError(nameof(definition), error);
        }

        return ModelState.IsValid;
    }

    private static RecommendationCounts Count(IReadOnlyList<ScoreResult> results) => new(
        results.Count(r => r.Recommendation == ScoreRecommendation.Approve),
        results.Count(r => r.Recommendation == ScoreRecommendation.ManualReview),
        results.Count(r => r.Recommendation == ScoreRecommendation.Refuse),
        results.Count == 0 ? 0 : Math.Round((decimal)results.Average(r => r.Score), 1));

    private static PolicyResponse ToResponse(ScoringPolicy p) =>
        new(p.Version, p.Definition, p.ChangeNote, p.CreatedByName, p.CreatedAt);
}
