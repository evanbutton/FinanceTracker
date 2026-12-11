using DocLedger.Core.Models;

namespace DocLedger.Core.Interfaces;

public interface IPdfTextReader
{
    IReadOnlyList<PdfPage> Read(byte[] pdf);
}

public interface IFieldExtractor
{
    Task<ExtractionResult> ExtractAsync(
        IReadOnlyList<PdfPage> pages, IReadOnlyList<FieldSpec> fields, CancellationToken ct = default);
}
