using DocLedger.Core.Extraction;
using DocLedger.Core.Interfaces;
using DocLedger.Core.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DocLedger.Api.Controllers;

public sealed record TableFileResult(string FileName, int Rows, int ToCheck, string? Error);

public sealed record TableExport(string? Csv, IReadOnlyList<TableFileResult> Files);

/// <summary>Converts statements to CSV. No model is used and nothing is saved.</summary>
[ApiController]
[Authorize]
[Route("api/tables")]
public class TablesController(IPdfWordReader reader) : ControllerBase
{
    private const int MaxFiles = 100;
    private const int MaxFileBytes = 25 * 1024 * 1024; // OCR copies contain page images
    private const long MaxRequestBytes = 300L * 1024 * 1024;

    [HttpPost("csv")]
    [RequestSizeLimit(MaxRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxRequestBytes)]
    public async Task<ActionResult<TableExport>> Csv(List<IFormFile> files, CancellationToken ct)
    {
        if (files.Count is 0 or > MaxFiles)
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: $"Choose 1 to {MaxFiles} PDFs.");

        List<TableRow> rows = [];
        List<TableFileResult> results = [];

        foreach (var file in files.OrderBy(f => f.FileName, StringComparer.OrdinalIgnoreCase))
        {
            ct.ThrowIfCancellationRequested();
            var name = Path.GetFileName(file.FileName);

            if (file.Length is 0 or > MaxFileBytes)
            {
                results.Add(new TableFileResult(name, 0, 0, "Files must be under 25 MB."));
                continue;
            }

            using var buffer = new MemoryStream();
            await file.CopyToAsync(buffer, ct);

            try
            {
                var found = StatementTableExtractor.Extract(name, reader.ReadWords(buffer.ToArray()));
                rows.AddRange(found);
                results.Add(new TableFileResult(name, found.Count, found.Count(r => r.Check == "CHECK"),
                    found.Count == 0 ? "No table found." : null));
            }
            catch (InvalidPdfException ex)
            {
                // One bad file shouldn't lose the rest of the batch.
                results.Add(new TableFileResult(name, 0, 0, ex.Message));
            }
        }

        return Ok(new TableExport(rows.Count > 0 ? StatementTableExtractor.ToCsv(rows) : null, results));
    }
}
