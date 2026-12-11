using System.Security.Cryptography;
using DocLedger.Core.Entities;
using DocLedger.Core.Extraction;
using DocLedger.Core.Interfaces;
using DocLedger.Core.Models;
using DocLedger.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace DocLedger.Infrastructure.Services;

public class DocumentService(
    AppDbContext db, IPdfTextReader reader, IFieldExtractor extractor,
    ITransactionCategorizer categorizer, TimeProvider clock) : IDocumentService
{
    private const int MaxPageSize = 100;

    public async Task<Document> IngestAsync(
        int ownerId, string fileName, byte[] pdf, DateOnly? documentDate, CancellationToken ct = default)
    {
        var hash = Convert.ToHexString(SHA256.HashData(pdf));
        if (await db.Documents.AnyAsync(d => d.OwnerId == ownerId && d.Sha256 == hash, ct))
            throw new DuplicateException("You've already uploaded this file.");

        var fields = await db.Fields.AsNoTracking()
            .Where(f => f.OwnerId == ownerId)
            .Select(f => new FieldSpec(f.Id, f.Name, f.Hint, f.Kind))
            .ToListAsync(ct);
        if (fields.Count == 0)
            throw new InvalidPdfException("Add at least one field to look for before uploading.");

        var pages = reader.Read(pdf);

        // Nothing is saved unless extraction succeeds, so a failed upload can simply be retried.
        var result = await extractor.ExtractAsync(pages, fields, ct);

        var rows = TransactionParser.Parse(pages);
        var categories = await categorizer.CategorizeAsync(
            rows.Select(r => (r.Description, r.IsCredit)).ToList(), ct);

        var document = new Document
        {
            OwnerId = ownerId,
            FileName = fileName.Length > 255 ? fileName[..255] : fileName,
            Sha256 = hash,
            PageCount = pages.Count,
            DocumentDate = documentDate ?? result.DocumentDate,
            UploadedAtUtc = clock.GetUtcNow().UtcDateTime,
            Values = result.Matches.Select(m => new ExtractedValue
            {
                FieldDefinitionId = m.FieldId,
                RawText = m.RawText,
                ScaledValue = m.ScaledValue,
                DateValue = m.DateValue,
                SourceLine = m.SourceLine,
                Page = m.Page
            }).ToList(),
            Transactions = rows.Select((r, i) => new Transaction
            {
                Account = r.Account,
                Date = r.Date,
                Description = r.Description,
                ScaledAmount = r.ScaledAmount,
                IsCredit = r.IsCredit,
                Category = categories[i]
            }).ToList()
        };

        db.Documents.Add(document);
        await db.SaveChangesAsync(ct);
        return (await GetByIdAsync(ownerId, document.Id, ct))!;
    }

    public async Task<PagedResult<Document>> GetAsync(int ownerId, DocumentQuery query, CancellationToken ct = default)
    {
        var page = Math.Max(query.Page, 1);
        var pageSize = Math.Clamp(query.PageSize, 1, MaxPageSize);
        var q = db.Documents.AsNoTracking().Where(d => d.OwnerId == ownerId);

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLower();
            q = q.Where(d => d.FileName.ToLower().Contains(term)
                || d.Values.Any(v => v.SourceLine.ToLower().Contains(term)));
        }

        var total = await q.CountAsync(ct);
        var items = await q
            .OrderByDescending(d => d.UploadedAtUtc).ThenByDescending(d => d.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Include(d => d.Values).ThenInclude(v => v.Field)
            .ToListAsync(ct);

        return new PagedResult<Document>(items, page, pageSize, total);
    }

    public Task<Document?> GetByIdAsync(int ownerId, int id, CancellationToken ct = default) =>
        db.Documents.AsNoTracking()
            .Include(d => d.Values).ThenInclude(v => v.Field)
            .FirstOrDefaultAsync(d => d.Id == id && d.OwnerId == ownerId, ct);

    public async Task<bool> SetDateAsync(int ownerId, int id, DateOnly? date, CancellationToken ct = default)
    {
        var document = await db.Documents.FirstOrDefaultAsync(d => d.Id == id && d.OwnerId == ownerId, ct);
        if (document is null)
            return false;

        document.DocumentDate = date;
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<bool> DeleteAsync(int ownerId, int id, CancellationToken ct = default)
    {
        var document = await db.Documents.FirstOrDefaultAsync(d => d.Id == id && d.OwnerId == ownerId, ct);
        if (document is null)
            return false;

        db.Documents.Remove(document);
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<TransactionMonth> GetTransactionsAsync(
        int ownerId, string? month, CancellationToken ct = default)
    {
        var mine = db.Transactions.AsNoTracking().Where(t => t.Document.OwnerId == ownerId);

        var months = (await mine.Select(t => t.Date).Distinct().ToListAsync(ct))
            .Select(d => d.ToString("yyyy-MM")).Distinct().OrderDescending().ToList();

        var selected = month is not null && months.Contains(month) ? month : months.FirstOrDefault();
        if (selected is null)
            return new TransactionMonth(null, months, []);

        var from = DateOnly.ParseExact(selected + "-01", "yyyy-MM-dd");
        var to = from.AddMonths(1);
        var rows = await mine.Where(t => t.Date >= from && t.Date < to)
            .OrderBy(t => t.Date).ThenBy(t => t.Id)
            .ToListAsync(ct);

        return new TransactionMonth(selected, months, rows.Select(t => new TransactionRow(
            t.Id, t.Date, t.Account, t.Description, ValueParser.FromScaled(t.ScaledAmount),
            t.IsCredit, t.Category)).ToList());
    }

    public async Task<FieldInsights?> GetInsightsAsync(
        int ownerId, int fieldId, DateOnly? from, DateOnly? to, CancellationToken ct = default)
    {
        var field = await db.Fields.AsNoTracking()
            .FirstOrDefaultAsync(f => f.Id == fieldId && f.OwnerId == ownerId, ct);
        if (field is null)
            return null;

        var q = db.Values.AsNoTracking()
            .Where(v => v.FieldDefinitionId == fieldId && v.Document.OwnerId == ownerId && v.ScaledValue != null);
        if (from is not null)
            q = q.Where(v => v.Document.DocumentDate >= from);
        if (to is not null)
            q = q.Where(v => v.Document.DocumentDate <= to);

        var rows = await q
            .Select(v => new { v.DocumentId, v.Document.FileName, v.Document.DocumentDate, Scaled = v.ScaledValue!.Value })
            .ToListAsync(ct);

        // Personal-scale data, so aggregate in memory.
        var series = rows
            .Where(r => r.DocumentDate is not null)
            .OrderBy(r => r.DocumentDate).ThenBy(r => r.DocumentId)
            .Select(r => new SeriesPoint(r.DocumentId, r.FileName, r.DocumentDate!.Value, ValueParser.FromScaled(r.Scaled)))
            .ToList();

        var monthly = field.IsAdditive
            ? series.GroupBy(p => p.Date.ToString("yyyy-MM"))
                .Select(g => new MonthlyTotal(g.Key, g.Sum(p => p.Value), g.Count()))
                .ToList()
            : [];

        var values = rows.Select(r => ValueParser.FromScaled(r.Scaled)).ToList();
        var any = values.Count > 0;

        return new FieldInsights(
            values.Count,
            any && field.IsAdditive ? values.Sum() : null,
            any ? decimal.Round(values.Average(), 4) : null,
            any ? values.Min() : null,
            any ? values.Max() : null,
            series.Count > 0 ? series[^1].Value : null,
            rows.Count - series.Count,
            series,
            monthly);
    }
}
