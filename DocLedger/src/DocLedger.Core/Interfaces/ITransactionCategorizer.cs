namespace DocLedger.Core.Interfaces;

public interface ITransactionCategorizer
{
    /// <summary>One category per item, in order. Never fails the upload: unknowns come back as "Other".</summary>
    Task<IReadOnlyList<string>> CategorizeAsync(
        IReadOnlyList<(string Description, bool IsCredit)> items, CancellationToken ct = default);
}
