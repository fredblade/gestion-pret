using GestionPret.Domain.Applications;
using GestionPret.Domain.Auditing;
using GestionPret.Infrastructure.Persistence;
using GestionPret.Infrastructure.Seeding;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace GestionPret.IntegrationTests;

public class DemoSeedTests(ApiFixture api)
{
    /// <summary>Starts the API on a new empty database and returns what the demo seed produced.</summary>
    private async Task<(List<string> Files, List<List<AuditEntry>> Trails)> SeedAsync(string database)
    {
        var connection = new NpgsqlConnectionStringBuilder(api.ConnectionString) { Database = database };
        await using var host = api.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:Database", connection.ConnectionString);
            builder.UseSetting("Demo:Enabled", "true");
            builder.UseSetting("Demo:Password", ApiFixture.Password);
        });
        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var files = await db.LoanApplications.AsNoTracking().OrderBy(a => a.Number).ToListAsync();
        var entries = await db.AuditEntries.AsNoTracking().OrderBy(e => e.Sequence).ToListAsync();
        var summary = files.Select(a => $"{a.Number[8..]} {a.Status} {a.Amount:0} {a.Evaluation?.Score}").ToList();
        return (summary, entries.GroupBy(e => e.StreamId).Select(g => g.ToList()).ToList());
    }

    [Fact]
    public async Task The_demo_seed_is_reproducible_and_leaves_valid_audit_trails()
    {
        var first = await SeedAsync("seed_first");
        var second = await SeedAsync("seed_second");

        Assert.Equal(DemoSeeder.ApplicationCount, first.Files.Count);
        Assert.Equal(first.Files, second.Files);
        Assert.All(first.Trails, trail => Assert.True(AuditEntry.IsChainValid(trail)));
        Assert.All(Enum.GetValues<LoanStatus>().Except([LoanStatus.Withdrawn]),
            status => Assert.Contains(first.Files, line => line.Contains($" {status} ")));
    }
}
