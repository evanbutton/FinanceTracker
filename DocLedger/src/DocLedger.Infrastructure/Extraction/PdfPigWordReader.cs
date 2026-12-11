using DocLedger.Core.Extraction;
using DocLedger.Core.Interfaces;
using DocLedger.Core.Models;
using UglyToad.PdfPig;

namespace DocLedger.Infrastructure.Extraction;

public class PdfPigWordReader : IPdfWordReader
{
    private const int MaxPages = 50;

    public IReadOnlyList<IReadOnlyList<PositionedWord>> ReadWords(byte[] pdf)
    {
        List<IReadOnlyList<PositionedWord>> pages = [];
        try
        {
            using var document = PdfDocument.Open(pdf);
            if (document.NumberOfPages > MaxPages)
                throw new InvalidPdfException($"PDFs are limited to {MaxPages} pages.");

            foreach (var page in document.GetPages())
            {
                pages.Add(page.GetWords()
                    .Select(w => new PositionedWord(
                        w.Text, w.BoundingBox.Left, w.BoundingBox.Right, w.Letters[0].StartBaseLine.Y))
                    .ToList());
            }
        }
        catch (Exception ex) when (ex is not InvalidPdfException)
        {
            throw new InvalidPdfException("Couldn't be read as a PDF. It may be damaged or password-protected.");
        }

        if (pages.All(p => p.Count == 0))
            throw new InvalidPdfException("No text found. Run it through the OCR script first.");

        return pages;
    }
}
