using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using GestionPret.Api.Contracts;
using GestionPret.Domain;
using GestionPret.Domain.Applications;
using GestionPret.Infrastructure.Seeding;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;

[assembly: AssemblyFixture(typeof(GestionPret.IntegrationTests.ApiFixture))]

namespace GestionPret.IntegrationTests;

/// <summary>The real API on a real PostgreSQL started for the test run.</summary>
public sealed class ApiFixture : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string Password = "Test-Password-2026!";

    private readonly PostgreSqlContainer _database = new PostgreSqlBuilder("postgres:17-alpine").Build();

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    public async ValueTask InitializeAsync()
    {
        await _database.StartAsync();
        using var client = CreateClient(); // Starts the host, which migrates the database.

        using var scope = Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<DatabaseInitializer>();
        await users.EnsureUserAsync("applicant@test.local", "Demandeur Test", Password, Roles.Applicant);
        await users.EnsureUserAsync("other@test.local", "Autre Demandeur", Password, Roles.Applicant);
        await users.EnsureUserAsync("analyst@test.local", "Analyste Test", Password, Roles.Analyst);
        await users.EnsureUserAsync("analyst2@test.local", "Analyste Deux", Password, Roles.Analyst);
        await users.EnsureUserAsync("manager@test.local", "Gestionnaire Test", Password, Roles.Manager);
        await users.EnsureUserAsync("admin@test.local", "Admin Test", Password, Roles.Admin);
        await users.EnsureUserAsync("hybrid@test.local", "Analyste Gestionnaire", Password, Roles.Analyst, Roles.Manager);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:Database", _database.GetConnectionString());
        builder.UseSetting("Database:MigrateOnStartup", "true");
        builder.UseSetting("RateLimiting:AuthPerMinute", "1000");
        builder.UseSetting("Serilog:MinimumLevel:Default", "Warning");
    }

    public string ConnectionString => _database.GetConnectionString();

    public async Task<HttpClient> SignInAsync(string name)
    {
        var client = CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest($"{name}@test.local", Password));
        response.EnsureSuccessStatusCode();
        var session = await response.Content.ReadFromJsonAsync<SessionResponse>(Json);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session!.Token);
        return client;
    }

    public static object ValidDetails(decimal amount = 18_000, decimal income = 85_000) => new
    {
        product = "Auto",
        amount,
        termMonths = 60,
        purpose = "Achat d'un véhicule",
        annualGrossIncome = income,
        monthlyHousingCost = 1_300,
        monthlyDebtPayments = 150,
        employmentStatus = "Permanent",
        employmentMonths = 48,
    };

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _database.DisposeAsync();
    }
}

internal static class HttpExtensions
{
    public static async Task<T> ReadAsync<T>(this Task<HttpResponseMessage> request)
    {
        var response = await request;
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, $"{(int)response.StatusCode}: {body}");
        return JsonSerializer.Deserialize<T>(body, ApiFixture.Json)!;
    }

    public static Task<ApplicationDetail> ActAsync(this HttpClient client, ApplicationDetail file, string action, object? extra = null)
    {
        var body = new Dictionary<string, object> { ["version"] = file.Version };
        foreach (var property in extra?.GetType().GetProperties() ?? [])
        {
            body[property.Name] = property.GetValue(extra)!;
        }

        return client.PostAsJsonAsync($"/api/applications/{file.Id}/{action}", body).ReadAsync<ApplicationDetail>();
    }

    /// <summary>A file created and submitted by the applicant.</summary>
    public static async Task<ApplicationDetail> SubmittedFileAsync(this HttpClient applicant)
    {
        var draft = await applicant.PostAsJsonAsync("/api/applications", ApiFixture.ValidDetails()).ReadAsync<ApplicationDetail>();
        return await applicant.ActAsync(draft, "submit");
    }

    public static Task<ApplicationDetail> GetFileAsync(this HttpClient client, Guid id) =>
        client.GetAsync($"/api/applications/{id}").ReadAsync<ApplicationDetail>();
}
