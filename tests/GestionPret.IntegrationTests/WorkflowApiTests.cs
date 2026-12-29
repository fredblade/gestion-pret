using System.Net;
using System.Net.Http.Json;
using GestionPret.Api.Contracts;
using GestionPret.Domain.Applications;
using Npgsql;

namespace GestionPret.IntegrationTests;

public class WorkflowApiTests(ApiFixture api)
{
    private const string Comment = "Dossier analysé, pièces justificatives vérifiées.";

    [Fact]
    public async Task A_file_goes_through_the_whole_workflow_with_a_complete_audit_trail()
    {
        var applicant = await api.SignInAsync("applicant");
        var analyst = await api.SignInAsync("analyst");
        var manager = await api.SignInAsync("manager");

        var submitted = await applicant.SubmittedFileAsync();
        Assert.Equal(LoanStatus.Submitted, submitted.Status);
        Assert.Null(submitted.Assessment);

        var review = await analyst.ActAsync(await analyst.GetFileAsync(submitted.Id), "start-review");
        Assert.NotNull(review.Assessment?.Evaluation);
        var approve = review.Assessment!.Evaluation!.Recommendation != Domain.Scoring.ScoreRecommendation.Refuse;
        var pending = await analyst.ActAsync(review, "recommendation", new { approve, comment = Comment });
        var decided = await manager.ActAsync(await manager.GetFileAsync(pending.Id), "decision", new { approve, comment = Comment });

        Assert.Equal(approve ? LoanStatus.Approved : LoanStatus.Refused, decided.Status);
        var audit = await manager.GetAsync($"/api/applications/{decided.Id}/audit").ReadAsync<AuditResponse>();
        Assert.True(audit.ChainValid);
        Assert.Equal(["created", "submitted", "review_started", "recommended", approve ? "approved" : "refused"],
            audit.Entries.Select(e => e.Action));
    }

    [Fact]
    public async Task One_person_with_both_roles_cannot_recommend_and_decide()
    {
        var applicant = await api.SignInAsync("applicant");
        var hybrid = await api.SignInAsync("hybrid");
        var file = await applicant.SubmittedFileAsync();
        var review = await hybrid.ActAsync(file, "start-review");
        var pending = await hybrid.ActAsync(review, "recommendation", new { approve = true, comment = Comment });

        var response = await hybrid.PostAsJsonAsync($"/api/applications/{file.Id}/decision",
            new { version = pending.Version, approve = true, comment = Comment });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Theory]
    [InlineData("applicant", HttpStatusCode.Conflict)]
    [InlineData("analyst", HttpStatusCode.Conflict)]
    [InlineData("manager", HttpStatusCode.Conflict)]
    [InlineData("admin", HttpStatusCode.Forbidden)]
    public async Task Nobody_decides_a_file_that_was_not_analysed(string user, HttpStatusCode expected)
    {
        var applicant = await api.SignInAsync("applicant");
        var file = await applicant.SubmittedFileAsync();
        var client = await api.SignInAsync(user);

        var response = await client.PostAsJsonAsync($"/api/applications/{file.Id}/decision",
            new { version = file.Version, approve = true, comment = Comment });

        Assert.Equal(expected, response.StatusCode);
        Assert.Equal(LoanStatus.Submitted, (await applicant.GetFileAsync(file.Id)).Status);
    }

    [Fact]
    public async Task A_stale_screen_is_rejected()
    {
        var applicant = await api.SignInAsync("applicant");
        var file = await applicant.SubmittedFileAsync();
        var first = await api.SignInAsync("analyst");
        var second = await api.SignInAsync("analyst2");
        await first.ActAsync(file, "start-review");

        var response = await second.PostAsJsonAsync($"/api/applications/{file.Id}/start-review", new { version = file.Version });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Applicants_only_see_their_own_files()
    {
        var applicant = await api.SignInAsync("applicant");
        var file = await applicant.SubmittedFileAsync();
        var other = await api.SignInAsync("other");

        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/api/applications/{file.Id}")).StatusCode);
        var list = await other.GetAsync("/api/applications?pageSize=100").ReadAsync<PagedResponse<ApplicationSummary>>();
        Assert.DoesNotContain(list.Items, item => item.Id == file.Id);
        Assert.Equal(HttpStatusCode.Forbidden, (await other.GetAsync($"/api/applications/{file.Id}/audit")).StatusCode);
    }

    [Fact]
    public async Task Staff_do_not_see_drafts()
    {
        var applicant = await api.SignInAsync("applicant");
        var draft = await applicant.PostAsJsonAsync("/api/applications", ApiFixture.ValidDetails()).ReadAsync<ApplicationDetail>();
        var analyst = await api.SignInAsync("analyst");

        Assert.Equal(HttpStatusCode.NotFound, (await analyst.GetAsync($"/api/applications/{draft.Id}")).StatusCode);
    }

    [Theory]
    [InlineData("UPDATE audit_entries SET \"ActorName\" = 'x'")]
    [InlineData("DELETE FROM audit_entries")]
    [InlineData("TRUNCATE audit_entries")]
    [InlineData("UPDATE scoring_policies SET \"ChangeNote\" = 'x'")]
    public async Task The_database_refuses_to_rewrite_history(string sql)
    {
        var applicant = await api.SignInAsync("applicant");
        await applicant.SubmittedFileAsync();
        await using var connection = new NpgsqlConnection(api.ConnectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new NpgsqlCommand(sql, connection);

        var error = await Assert.ThrowsAsync<PostgresException>(() => command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken));

        Assert.Contains("append-only", error.MessageText);
    }
}
