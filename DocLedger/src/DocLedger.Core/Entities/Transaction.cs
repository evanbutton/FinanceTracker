namespace DocLedger.Core.Entities;

/// <summary>One row of an account's activity table on a statement.</summary>
public class Transaction
{
    public int Id { get; set; }
    public int DocumentId { get; set; }
    public Document Document { get; set; } = null!;
    public string Account { get; set; } = string.Empty;
    public DateOnly Date { get; set; }
    public string Description { get; set; } = string.Empty;

    /// <summary>Always positive, times 10,000 (see ExtractedValue.ScaledValue).</summary>
    public long ScaledAmount { get; set; }

    public bool IsCredit { get; set; }
    public string Category { get; set; } = string.Empty;
}
