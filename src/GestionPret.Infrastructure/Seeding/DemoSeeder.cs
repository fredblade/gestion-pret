using System.Security.Cryptography;
using System.Text;
using GestionPret.Domain;
using GestionPret.Domain.Applications;
using GestionPret.Domain.Scoring;
using GestionPret.Infrastructure.Credit;
using GestionPret.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GestionPret.Infrastructure.Seeding;

/// <summary>
/// Synthetic, reproducible demo data. Every file goes through the real domain methods, so the
/// seed cannot create a state the application itself could not reach.
/// </summary>
public sealed class DemoSeeder(
    AppDbContext db,
    DatabaseInitializer initializer,
    AuditTrail audit,
    ICreditBureau bureau,
    TimeProvider clock)
{
    public const int ApplicationCount = 160;

    private static readonly string[] FirstNames = ["Camille", "Félix", "Léa", "Olivier", "Maude", "Samuel", "Rosalie", "Thomas", "Noémie", "Antoine", "Juliette", "Xavier"];
    private static readonly string[] LastNames = ["Tremblay", "Gagnon", "Roy", "Côté", "Bouchard", "Gauthier", "Morin", "Lavoie", "Fortin", "Pelletier"];

    public async Task SeedAsync(string password, CancellationToken cancellationToken = default)
    {
        if (await db.LoanApplications.AnyAsync(cancellationToken))
        {
            return;
        }

        var demandeur = await CreateActor("demandeur@demo.test", "Dominique Demandeur", password, Roles.Applicant);
        var analyst = await CreateActor("analyste@demo.test", "Ariane Analyste", password, Roles.Analyst);
        var secondAnalyst = await CreateActor("analyste2@demo.test", "Benoît Analyste", password, Roles.Analyst);
        var manager = await CreateActor("gestionnaire@demo.test", "Geneviève Gestionnaire", password, Roles.Manager);
        await CreateActor("admin@demo.test", "Alex Admin", password, Roles.Admin);

        var applicants = new List<Actor> { demandeur };
        for (var i = 0; i < 40; i++)
        {
            var name = $"{FirstNames[i % FirstNames.Length]} {LastNames[(i * 7) % LastNames.Length]}";
            applicants.Add(await CreateActor($"client{i + 1:00}@demo.test", name, password, Roles.Applicant));
        }

        var policy = await db.ScoringPolicies.AsNoTracking().OrderByDescending(p => p.Version).FirstAsync(cancellationToken);
        var random = new Random(42);
        var now = clock.GetUtcNow();

        // Oldest first, so that file numbers follow creation dates.
        var ages = Enumerable.Range(0, ApplicationCount).Select(_ => random.Next(1, 365)).OrderDescending().ToList();
        for (var i = 0; i < ApplicationCount; i++)
        {
            // Every tenth file belongs to the main demo applicant.
            var applicant = i % 10 == 0 ? demandeur : applicants[1 + random.Next(applicants.Count - 1)];
            var created = now.AddDays(-ages[i]).AddMinutes(-random.Next(0, 600));
            await CreateApplication(random, applicant, random.Next(2) == 0 ? analyst : secondAnalyst, manager, policy, created, now, ages[i], cancellationToken);
        }
    }

    private async Task CreateApplication(
        Random random, Actor applicant, Actor analyst, Actor manager, ScoringPolicy policy,
        DateTimeOffset created, DateTimeOffset now, int ageInDays, CancellationToken cancellationToken)
    {
        var details = RandomDetails(random);
        var sequence = await db.Database
            .SqlQuery<long>($"SELECT nextval('loan_number_seq') AS \"Value\"")
            .SingleAsync(cancellationToken);
        var application = LoanApplication.CreateDraft($"PR-{created.Year}-{sequence:000000}", applicant, details, created);
        db.LoanApplications.Add(application);
        await Record(application, applicant, "created", created, null);

        // How far the file went: recent files are still in progress, old ones are decided.
        var progress = random.NextDouble() + (ageInDays > 30 ? 0.7 : 0);
        var at = created;
        DateTimeOffset Next(int maxHours) => at = Min(at.AddMinutes(random.Next(10, maxHours * 60)), now);

        if (progress >= 0.12)
        {
            var report = bureau.GetReport(applicant.Id);
            var evaluation = ScoringEngine.Evaluate(details, report, policy.Definition, policy.Version);
            var from = application.Status;
            application.Submit(applicant, report, evaluation, Next(12));
            await Record(application, applicant, "submitted", at, from, new { evaluation.Score, evaluation.Recommendation, evaluation.PolicyVersion });

            if (progress >= 0.32)
            {
                from = application.Status;
                application.StartReview(analyst, Next(48));
                await Record(application, analyst, "review_started", at, from);
            }

            var approve = evaluation.Recommendation == ScoreRecommendation.Approve
                || (evaluation.Recommendation == ScoreRecommendation.ManualReview && random.NextDouble() < 0.6);
            if (progress >= 0.50)
            {
                from = application.Status;
                application.Recommend(analyst, approve, approve
                    ? "Capacité de remboursement jugée suffisante après vérification des pièces."
                    : "Capacité de remboursement insuffisante selon les renseignements fournis.", Next(72));
                await Record(application, analyst, "recommended", at, from, new { approve });
            }

            if (progress >= 0.68)
            {
                // A few decisions go against the analyst or the score (a justified override).
                var overrideRate = evaluation.Recommendation == ScoreRecommendation.ManualReview ? 0.15 : 0.05;
                var decision = random.NextDouble() < overrideRate ? !approve : approve;
                decision = decision && !evaluation.HasKnockout;
                from = application.Status;
                application.Decide(manager, decision, decision
                    ? "Approuvée : dossier conforme à la tolérance au risque après examen des garanties."
                    : "Demande refusée : le risque dépasse la tolérance de la politique.", Next(48));
                await Record(application, manager, decision ? "approved" : "refused", at, from, new { application.IsOverride });
            }
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private Task Record(LoanApplication application, Actor actor, string action, DateTimeOffset at, LoanStatus? from, object? details = null) =>
        audit.RecordAsync(application.Id.ToString(), actor, action, at, from?.ToString(), application.Status.ToString(), details);

    private async Task<Actor> CreateActor(string email, string name, string password, string role)
    {
        // The simulated credit bureau derives its figures from the id, so the id must be stable.
        var id = new Guid(SHA256.HashData(Encoding.UTF8.GetBytes(email)).AsSpan(0, 16));
        var user = await initializer.EnsureUserAsync(id, email, name, password, role);
        return new Actor(user.Id, user.FullName, [role]);
    }

    private static DateTimeOffset Min(DateTimeOffset a, DateTimeOffset b) => a < b ? a : b;

    private static LoanDetails RandomDetails(Random random)
    {
        var product = (LoanProduct)random.Next(3);
        var (amount, term, purpose) = product switch
        {
            LoanProduct.Personal => (random.Next(2, 41) * 1_000m, 12 * random.Next(1, 6), "Consolidation de dettes et imprévus"),
            LoanProduct.Auto => (random.Next(10, 71) * 1_000m, 12 * random.Next(3, 9), "Achat d'un véhicule"),
            _ => (random.Next(10, 101) * 1_000m, 12 * random.Next(5, 11), "Rénovation de la résidence"),
        };
        var income = random.Next(34, 141) * 1_000m;
        var monthly = income / 12;
        var employment = random.NextDouble() switch
        {
            < 0.68 => EmploymentStatus.Permanent,
            < 0.80 => EmploymentStatus.Contract,
            < 0.90 => EmploymentStatus.SelfEmployed,
            < 0.97 => EmploymentStatus.Retired,
            _ => EmploymentStatus.Unemployed,
        };
        return new LoanDetails(
            product, amount, term, purpose, income,
            Math.Round(monthly * (decimal)(0.12 + random.NextDouble() * 0.24), 0),
            Math.Round(monthly * (decimal)(random.NextDouble() * 0.14), 0),
            employment,
            random.Next(1, 180));
    }
}
