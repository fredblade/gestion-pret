using GestionPret.Api.Services;
using GestionPret.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GestionPret.Api.Controllers;

[Route("api/reporting")]
[Authorize(Roles = Roles.Manager)]
public sealed class ReportingController(DashboardService dashboard, ExportService exports, ILogger<ReportingController> logger) : ApiController
{
    [HttpGet("dashboard")]
    public Task<DashboardResponse> Dashboard(CancellationToken cancellationToken) => dashboard.GetAsync(cancellationToken);

    [HttpGet("applications.csv"), Produces("text/csv")]
    public async Task<FileContentResult> Csv(CancellationToken cancellationToken)
    {
        LogExport("csv");
        return File(await exports.CsvAsync(cancellationToken), "text/csv; charset=utf-8", "demandes.csv");
    }

    [HttpGet("applications.xlsx"), Produces("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet")]
    public async Task<FileContentResult> Excel(CancellationToken cancellationToken)
    {
        LogExport("xlsx");
        return File(await exports.ExcelAsync(cancellationToken),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "demandes.xlsx");
    }

    private void LogExport(string format) => logger.LogInformation("Export {Format} by {ActorId}", format, CurrentActor.Id);
}
