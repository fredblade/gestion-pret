using GestionPret.Domain.Applications;
using GestionPret.Domain.Auditing;
using GestionPret.Domain.Scoring;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace GestionPret.Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options)
    : IdentityDbContext<AppUser, IdentityRole<Guid>, Guid>(options)
{
    public const string LoanNumberSequence = "loan_number_seq";

    public DbSet<LoanApplication> LoanApplications => Set<LoanApplication>();
    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();
    public DbSet<ScoringPolicy> ScoringPolicies => Set<ScoringPolicy>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.HasSequence<long>(LoanNumberSequence);

        builder.Entity<AppUser>().Property(u => u.FullName).HasMaxLength(100);

        builder.Entity<LoanApplication>(loan =>
        {
            loan.ToTable("loan_applications");
            loan.Property(x => x.Number).HasMaxLength(20);
            loan.HasIndex(x => x.Number).IsUnique();
            loan.HasIndex(x => x.ApplicantId);
            loan.HasIndex(x => new { x.Status, x.SubmittedAt });
            loan.Property(x => x.ApplicantName).HasMaxLength(100);
            loan.Property(x => x.Purpose).HasMaxLength(500);
            loan.Property(x => x.AnalystComment).HasMaxLength(2000);
            loan.Property(x => x.DecisionComment).HasMaxLength(2000);
            loan.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            loan.Property(x => x.Product).HasConversion<string>().HasMaxLength(20);
            loan.Property(x => x.EmploymentStatus).HasConversion<string>().HasMaxLength(20);
            foreach (var money in new[] { nameof(LoanApplication.Amount), nameof(LoanApplication.AnnualGrossIncome), nameof(LoanApplication.MonthlyHousingCost), nameof(LoanApplication.MonthlyDebtPayments) })
            {
                loan.Property<decimal>(money).HasPrecision(12, 2);
            }

            loan.Property(x => x.Evaluation).IsJsonDocument();
            loan.Property(x => x.Version).IsRowVersion();
        });

        builder.Entity<AuditEntry>(audit =>
        {
            audit.ToTable("audit_entries");
            audit.Property(x => x.StreamId).HasMaxLength(50);
            audit.HasIndex(x => new { x.StreamId, x.Sequence }).IsUnique();
            audit.Property(x => x.ActorName).HasMaxLength(100);
            audit.Property(x => x.Action).HasMaxLength(40);
            audit.Property(x => x.FromStatus).HasMaxLength(20);
            audit.Property(x => x.ToStatus).HasMaxLength(20);
            audit.Property(x => x.Hash).HasMaxLength(64);
            audit.Property(x => x.PreviousHash).HasMaxLength(64);
        });

        builder.Entity<ScoringPolicy>(policy =>
        {
            policy.ToTable("scoring_policies");
            policy.HasKey(x => x.Version);
            policy.Property(x => x.Version).ValueGeneratedNever();
            policy.Property(x => x.Definition).IsJsonDocument();
            policy.Property(x => x.ChangeNote).HasMaxLength(500);
            policy.Property(x => x.CreatedByName).HasMaxLength(100);
        });
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        GuardAppendOnly();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        GuardAppendOnly();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    /// <summary>First line of defence; the database trigger (see migrations) is the second.</summary>
    private void GuardAppendOnly()
    {
        var tampered = ChangeTracker.Entries()
            .Any(e => e.Entity is AuditEntry or ScoringPolicy && e.State is EntityState.Modified or EntityState.Deleted);
        if (tampered)
        {
            throw new InvalidOperationException("Audit entries and scoring policy versions are append-only.");
        }
    }
}
