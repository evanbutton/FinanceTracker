using System.Text;
using DocLedger.Core.Models;

namespace DocLedger.Core.Extraction;

/// <summary>Splits a document on line boundaries so each request fits in the model's context window.</summary>
public static class TextChunker
{
    public static IEnumerable<string> Chunk(IReadOnlyList<PdfPage> pages, int maxChars)
    {
        var chunk = new StringBuilder();
        foreach (var line in pages.SelectMany(p => p.Text.Split('\n')))
        {
            if (chunk.Length > 0 && chunk.Length + line.Length + 1 > maxChars)
            {
                yield return chunk.ToString();
                chunk.Clear();
            }
            chunk.Append(line.Length > maxChars ? line[..maxChars] : line).Append('\n');
        }

        if (chunk.Length > 0)
            yield return chunk.ToString();
    }
}
