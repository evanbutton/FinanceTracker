using DocLedger.Core.Interfaces;
using DocLedger.Core.Models;
using UglyToad.PdfPig;

namespace DocLedger.Infrastructure.Extraction;

public class PdfPigTextReader : IPdfTextReader
{
    private const int MaxPages = 50;
    private const double SameLineTolerance = 3; // PDF points

    public IReadOnlyList<PdfPage> Read(byte[] pdf)
    {
        List<PdfPage> pages = [];
        try
        {
            using var document = PdfDocument.Open(pdf);
            if (document.NumberOfPages > MaxPages)
                throw new InvalidPdfException($"PDFs are limited to {MaxPages} pages.");

            foreach (var page in document.GetPages())
            {
                // Rebuild visual rows so a label and its amount in the next column stay on one line.
                var rows = new List<(double Y, List<(double X, string Text)> Words)>();
                foreach (var word in page.GetWords().OrderByDescending(w => w.Letters[0].StartBaseLine.Y))
                {
                    var y = word.Letters[0].StartBaseLine.Y;
                    if (rows.Count == 0 || rows[^1].Y - y > SameLineTolerance)
                        rows.Add((y, []));
                    rows[^1].Words.Add((word.BoundingBox.Left, word.Text));
                }

                var text = string.Join("\n", rows.Select(r => string.Join(" ", r.Words.OrderBy(w => w.X).Select(w => w.Text))));
                pages.Add(new PdfPage(page.Number, text));
            }
        }
        catch (Exception ex) when (ex is not InvalidPdfException)
        {
            throw new InvalidPdfException("That file couldn't be read as a PDF. It may be damaged or password-protected.");
        }

        if (pages.All(p => string.IsNullOrWhiteSpace(p.Text)))
            throw new InvalidPdfException("No text found. Scanned PDFs aren't supported yet.");

        return pages;
    }
}
