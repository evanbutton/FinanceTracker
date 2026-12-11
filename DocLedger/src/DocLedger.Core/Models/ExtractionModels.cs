using DocLedger.Core.Entities;

namespace DocLedger.Core.Models;

public sealed record PdfPage(int Number, string Text);

public sealed record FieldSpec(int Id, string Name, string? Hint, FieldKind Kind);

public sealed record FieldMatch(
    int FieldId, string RawText, string SourceLine, int Page, long? ScaledValue, DateOnly? DateValue);

public sealed record ExtractionResult(DateOnly? DocumentDate, IReadOnlyList<FieldMatch> Matches);

/// <summary>The PDF can't be processed (not a PDF, no text layer, too long).</summary>
public sealed class InvalidPdfException(string message) : Exception(message);

/// <summary>The local model is unreachable or returned something unusable.</summary>
public sealed class ExtractionFailedException(string message, Exception? inner = null) : Exception(message, inner);

public sealed class DuplicateException(string message) : Exception(message);
