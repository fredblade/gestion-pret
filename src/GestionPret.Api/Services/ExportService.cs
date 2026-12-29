using System.Globalization;
using System.Text;
using ClosedXML.Excel;
using GestionPret.Domain.Applications;
using GestionPret.Domain.Scoring;
using GestionPret.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GestionPret.Api.Services;

public sealed class ExportService(AppDbContext db)
{
    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-CA");

    private static readonly string[] Headers =
        ["Numéro", "Produit", "Montant", "Durée (mois)", "Statut", "Soumise le", "Décidée le", "Score", "Recommandation", "Dérogation", "Analyste", "Demandeur"];

    /// <summary>Submitted files only: drafts are the applicant's business, not management's.</summary>
    private async Task<List<object?[]>> RowsAsync(CancellationToken cancellationToken)
    {
        var files = await db.LoanApplications.AsNoTracking()
            .Where(a => a.SubmittedAt != null)
            .OrderBy(a => a.SubmittedAt)
            .ToListAsync(cancellationToken);
        return files.Select(a => new object?[]
        {
            a.Number, ProductName(a.Product), a.Amount, a.TermMonths, StatusName(a.Status),
            a.SubmittedAt!.Value.UtcDateTime, a.DecidedAt?.UtcDateTime, a.Evaluation?.Score,
            RecommendationName(a.Evaluation?.Recommendation), a.IsOverride ? "Oui" : "Non", a.AnalystName, a.ApplicantName,
        }).ToList();
    }

    /// <summary>Semicolons, decimal commas and a BOM, which is what Excel expects in French.</summary>
    public async Task<byte[]> CsvAsync(CancellationToken cancellationToken)
    {
        var csv = new StringBuilder().AppendJoin(';', Headers).Append("\r\n");
        foreach (var row in await RowsAsync(cancellationToken))
        {
            csv.AppendJoin(';', row.Select(Cell)).Append("\r\n");
        }

        return [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(csv.ToString())];
    }

    public async Task<byte[]> ExcelAsync(CancellationToken cancellationToken)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Demandes");
        var rows = await RowsAsync(cancellationToken);
        for (var column = 0; column < Headers.Length; column++)
        {
            sheet.Cell(1, column + 1).Value = Headers[column];
            for (var row = 0; row < rows.Count; row++)
            {
                // Typed values: ClosedXML stores strings as text, never as formulas.
                sheet.Cell(row + 2, column + 1).Value = XLCellValue.FromObject(rows[row][column]);
            }
        }

        sheet.Row(1).Style.Font.Bold = true;
        sheet.SheetView.FreezeRows(1);
        sheet.Column(3).Style.NumberFormat.Format = "#,##0.00 $";
        sheet.Range(2, 6, rows.Count + 2, 7).Style.DateFormat.Format = "yyyy-mm-dd";
        sheet.Columns().AdjustToContents();

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    public static string Cell(object? value)
    {
        var text = value switch
        {
            null => "",
            DateTime date => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            decimal money => money.ToString("0.00", French),
            _ => Convert.ToString(value, CultureInfo.InvariantCulture)!,
        };

        // A spreadsheet would execute a cell starting with these characters (CSV injection).
        if (value is string && text.Length > 0 && "=+-@\t\r".Contains(text[0]))
        {
            text = "'" + text;
        }

        return text.IndexOfAny([';', '"', '\n', '\r']) >= 0 ? $"\"{text.Replace("\"", "\"\"")}\"" : text;
    }

    private static string? RecommendationName(ScoreRecommendation? recommendation) => recommendation switch
    {
        ScoreRecommendation.Approve => "Approuver",
        ScoreRecommendation.ManualReview => "Examen manuel",
        ScoreRecommendation.Refuse => "Refuser",
        _ => null,
    };

    private static string ProductName(LoanProduct product) => product switch
    {
        LoanProduct.Personal => "Prêt personnel",
        LoanProduct.Auto => "Prêt auto",
        _ => "Prêt rénovation",
    };

    private static string StatusName(LoanStatus status) => status switch
    {
        LoanStatus.Draft => "Brouillon",
        LoanStatus.Submitted => "Soumise",
        LoanStatus.UnderReview => "En analyse",
        LoanStatus.PendingApproval => "En attente d'approbation",
        LoanStatus.Approved => "Approuvée",
        LoanStatus.Refused => "Refusée",
        _ => "Retirée",
    };
}
