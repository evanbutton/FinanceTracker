namespace DocLedger.Core.Models;

public sealed record SeriesPoint(int DocumentId, string FileName, DateOnly Date, decimal Value);

public sealed record MonthlyTotal(string Month, decimal Total, int Count);

public sealed record FieldInsights(
    int Count,
    decimal? Total,
    decimal? Average,
    decimal? Min,
    decimal? Max,
    decimal? Latest,
    int UndatedCount,
    IReadOnlyList<SeriesPoint> Series,
    IReadOnlyList<MonthlyTotal> Monthly);

public class DocumentQuery
{
    public string? Search { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}

public sealed record TransactionRow(
    int Id, DateOnly Date, string Account, string Description, decimal Amount, bool IsCredit, string Category);

public sealed record TransactionMonth(
    string? Month, IReadOnlyList<string> Months, IReadOnlyList<TransactionRow> Transactions);
