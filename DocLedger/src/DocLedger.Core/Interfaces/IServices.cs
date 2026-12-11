using DocLedger.Core.Entities;
using DocLedger.Core.Models;

namespace DocLedger.Core.Interfaces;

// Every method takes ownerId: users only ever see their own financial data.

public interface IFieldService
{
    Task<IReadOnlyList<FieldDefinition>> GetAsync(int ownerId, CancellationToken ct = default);
    Task<FieldDefinition> CreateAsync(
        int ownerId, string name, string? hint, FieldKind kind, bool isAdditive, CancellationToken ct = default);
    Task<bool> DeleteAsync(int ownerId, int id, CancellationToken ct = default);
    Task SeedDefaultsAsync(int ownerId, CancellationToken ct = default);
}

public interface IDocumentService
{
    Task<Document> IngestAsync(
        int ownerId, string fileName, byte[] pdf, DateOnly? documentDate, CancellationToken ct = default);
    Task<PagedResult<Document>> GetAsync(int ownerId, DocumentQuery query, CancellationToken ct = default);
    Task<Document?> GetByIdAsync(int ownerId, int id, CancellationToken ct = default);
    Task<bool> SetDateAsync(int ownerId, int id, DateOnly? date, CancellationToken ct = default);
    Task<bool> DeleteAsync(int ownerId, int id, CancellationToken ct = default);
    Task<TransactionMonth> GetTransactionsAsync(int ownerId, string? month, CancellationToken ct = default);
    Task<FieldInsights?> GetInsightsAsync(
        int ownerId, int fieldId, DateOnly? from, DateOnly? to, CancellationToken ct = default);
}
