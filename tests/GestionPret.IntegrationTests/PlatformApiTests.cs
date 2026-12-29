using System.Net;
using System.Net.Http.Json;
using System.Text;
using ClosedXML.Excel;
using GestionPret.Api.Contracts;
using GestionPret.Api.Services;
using GestionPret.Domain.Scoring;

namespace GestionPret.IntegrationTests;

public class PlatformApiTests(ApiFixture api)
{
    [Theory]
    [InlineData("/health/live")]
    [InlineData("/health/ready")]
    [InlineData("/openapi/v1.json")]
    public async Task Operational_endpoints_are_public(string path) =>
        Assert.Equal(HttpStatusCode.OK, (await api.CreateClient().GetAsync(path, TestContext.Current.CancellationToken)).StatusCode);

    [Theory]
    [InlineData("/api/applications")]
    [InlineData("/api/reporting/dashboard")]
    [InlineData("/api/users")]
    public async Task Everything_else_requires_a_token(string path) =>
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.CreateClient().GetAsync(path, TestContext.Current.CancellationToken)).StatusCode);

    [Theory]
    [InlineData("applicant", "/api/reporting/dashboard")]
    [InlineData("analyst", "/api/reporting/applications.csv")]
    [InlineData("manager", "/api/users")]
    [InlineData("admin", "/api/applications")]
    [InlineData("applicant", "/api/scoring-policies")]
    public async Task Roles_are_enforced(string user, string path)
    {
        var client = await api.SignInAsync(user);

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(path, TestContext.Current.CancellationToken)).StatusCode);
    }

    [Fact]
    public async Task Invalid_input_is_rejected_field_by_field()
    {
        var applicant = await api.SignInAsync("applicant");

        var response = await applicant.PostAsJsonAsync("/api/applications", new { amount = -5 }, TestContext.Current.CancellationToken);
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Amount", body);
        Assert.Contains("Product", body);
    }

    [Fact]
    public async Task Page_size_is_capped()
    {
        var analyst = await api.SignInAsync("analyst");

        var response = await analyst.GetAsync("/api/applications?pageSize=5000", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_wrong_password_is_refused_and_repeated_failures_lock_the_account()
    {
        var client = api.CreateClient();
        var register = await client.PostAsJsonAsync("/api/auth/register",
            new RegisterRequest("lock@test.local", "Verrou Test", ApiFixture.Password), TestContext.Current.CancellationToken);
        register.EnsureSuccessStatusCode();

        for (var attempt = 0; attempt < 5; attempt++)
        {
            var refused = await client.PostAsJsonAsync("/api/auth/login",
                new LoginRequest("lock@test.local", "wrong"), TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.Unauthorized, refused.StatusCode);
        }

        var locked = await client.PostAsJsonAsync("/api/auth/login",
            new LoginRequest("lock@test.local", ApiFixture.Password), TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Unauthorized, locked.StatusCode);
    }

    [Fact]
    public async Task Sign_in_attempts_are_rate_limited()
    {
        using var limited = api.WithWebHostBuilder(builder => builder.UseSetting("RateLimiting:AuthPerMinute", "3"));
        var client = limited.CreateClient();
        var statuses = new List<HttpStatusCode>();
        for (var attempt = 0; attempt < 5; attempt++)
        {
            var response = await client.PostAsJsonAsync("/api/auth/login",
                new LoginRequest("nobody@test.local", "wrong"), TestContext.Current.CancellationToken);
            statuses.Add(response.StatusCode);
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, statuses[^1]);
    }

    [Fact]
    public async Task Admin_cannot_change_own_roles_or_mix_admin_with_loan_work()
    {
        var admin = await api.SignInAsync("admin");
        var users = await admin.GetAsync("/api/users?pageSize=100").ReadAsync<PagedResponse<UserResponse>>();
        var self = users.Items.Single(u => u.Email == "admin@test.local");
        var other = users.Items.Single(u => u.Email == "other@test.local");

        var own = await admin.PutAsJsonAsync($"/api/users/{self.Id}/roles", new { roles = new[] { "manager" } }, TestContext.Current.CancellationToken);
        var mixed = await admin.PutAsJsonAsync($"/api/users/{other.Id}/roles", new { roles = new[] { "admin", "manager" } }, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Forbidden, own.StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, mixed.StatusCode);
    }

    [Fact]
    public async Task Impact_analysis_compares_a_proposed_policy_without_saving_it()
    {
        var applicant = await api.SignInAsync("applicant");
        await applicant.SubmittedFileAsync();
        var admin = await api.SignInAsync("admin");
        var everythingRefused = ScoringPolicyDefinition.Default() with { ApproveAt = 100, ReviewAt = 100 };
        var before = await admin.GetAsync("/api/scoring-policies").ReadAsync<List<PolicyResponse>>();

        var impact = await admin.PostAsJsonAsync("/api/scoring-policies/impact", new { definition = everythingRefused }, ApiFixture.Json)
            .ReadAsync<PolicyImpactResponse>();

        Assert.True(impact.Applications > 0);
        Assert.True(impact.Proposed.Refuse >= impact.Current.Refuse);
        var after = await admin.GetAsync("/api/scoring-policies").ReadAsync<List<PolicyResponse>>();
        Assert.Equal(before.Count, after.Count);
    }

    [Fact]
    public async Task Exports_contain_the_submitted_files()
    {
        var applicant = await api.SignInAsync("applicant");
        var file = await applicant.SubmittedFileAsync();
        var manager = await api.SignInAsync("manager");

        var csv = Encoding.UTF8.GetString(await manager.GetByteArrayAsync("/api/reporting/applications.csv", TestContext.Current.CancellationToken));
        var excel = await manager.GetByteArrayAsync("/api/reporting/applications.xlsx", TestContext.Current.CancellationToken);

        Assert.Contains(file.Number, csv);
        using var workbook = new XLWorkbook(new MemoryStream(excel));
        Assert.Contains(workbook.Worksheet(1).Column(1).CellsUsed(), cell => cell.GetString() == file.Number);
    }

    [Theory]
    [InlineData("=1+1", "'=1+1")]
    [InlineData("@SUM(A1)", "'@SUM(A1)")]
    [InlineData("a;b", "\"a;b\"")]
    [InlineData("Jean Roy", "Jean Roy")]
    public void Csv_cells_cannot_be_executed_by_a_spreadsheet(string input, string expected) =>
        Assert.Equal(expected, ExportService.Cell(input));
}
