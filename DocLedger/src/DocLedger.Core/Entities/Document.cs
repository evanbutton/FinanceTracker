namespace DocLedger.Core.Entities;

public enum FieldKind
{
    Money,
    Number,
    Date,
    Text
}

/// <summary>Something to look for in every uploaded PDF, e.g. "Net Pay".</summary>
public class FieldDefinition
{
    public int Id { get; set; }
    public int OwnerId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Hint { get; set; }
    public FieldKind Kind { get; set; }

    /// <summary>True when summing across documents is meaningful (pay, invoices), false for balances or rates.</summary>
    public bool IsAdditive { get; set; }
}

/// <summary>An uploaded PDF. Only what was extracted is stored, never the file itself.</summary>
public class Document
{
    public int Id { get; set; }
    public int OwnerId { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string Sha256 { get; set; } = string.Empty;
    public int PageCount { get; set; }
    public DateOnly? DocumentDate { get; set; }
    public DateTime UploadedAtUtc { get; set; }
    public List<ExtractedValue> Values { get; set; } = [];
    public List<Transaction> Transactions { get; set; } = [];
}

public class ExtractedValue
{
    public int Id { get; set; }
    public int DocumentId { get; set; }
    public Document Document { get; set; } = null!;
    public int FieldDefinitionId { get; set; }
    public FieldDefinition Field { get; set; } = null!;

    public string RawText { get; set; } = string.Empty;

    /// <summary>Money and Number values times 10,000. An integer keeps them exact in SQLite, which has no decimal type.</summary>
    public long? ScaledValue { get; set; }

    public DateOnly? DateValue { get; set; }

    /// <summary>The line of the PDF the value was found on.</summary>
    public string SourceLine { get; set; } = string.Empty;

    public int Page { get; set; }
}
