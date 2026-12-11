using DocLedger.Core.Extraction;

namespace DocLedger.Core.Interfaces;

public interface IPdfWordReader
{
    /// <summary>Each page's words with their positions.</summary>
    IReadOnlyList<IReadOnlyList<PositionedWord>> ReadWords(byte[] pdf);
}
