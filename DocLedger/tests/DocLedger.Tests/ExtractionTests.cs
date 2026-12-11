using DocLedger.Core.Entities;
using DocLedger.Core.Extraction;
using DocLedger.Core.Models;

namespace DocLedger.Tests;

public class ExtractionTests
{
    private static readonly FieldSpec NetPay = new(1, "Net Pay", null, FieldKind.Money);

    private static PdfPage[] Page(string text) => [new PdfPage(1, text)];

    [Theory]
    [InlineData("$1,234.56", 12_345_600)]
    [InlineData("(45.00)", -450_000)]
    [InlineData("-$3.5", -35_000)]
    public void ParsesAmounts(string text, long expected) => Assert.Equal(expected, ValueParser.ParseScaled(text));

    [Theory]
    [InlineData("2026-03-05")]
    [InlineData("3/5/2026")]
    [InlineData("March 5, 2026")]
    public void ParsesDates(string text) => Assert.Equal(new DateOnly(2026, 3, 5), ValueParser.ParseDate(text));

    [Fact]
    public void AcceptsAValueThatIsOnThePage()
    {
        var match = SourceVerifier.Verify(NetPay, "$2,100.00", null, Page("Gross Pay $2,800.00\nNet Pay   $2,100.00"));

        Assert.NotNull(match);
        Assert.Equal(21_000_000, match.ScaledValue);
        Assert.Equal("Net Pay $2,100.00", match.SourceLine);
    }

    [Theory]
    [InlineData("999.00")]  // not on the page at all
    [InlineData("100.00")]  // only part of 2,100.00
    [InlineData("2100.00")] // reformatted by the model
    public void RejectsAValueThatIsNotOnThePage(string value) =>
        Assert.Null(SourceVerifier.Verify(NetPay, value, null, Page("Net Pay $2,100.00")));

    [Theory]
    [InlineData("Adjustment ($45.00)")]
    [InlineData("Adjustment -$45.00")]
    [InlineData("Adjustment 45.00-")]
    public void TakesTheSignFromThePage(string line) =>
        Assert.Equal(-450_000, SourceVerifier.Verify(NetPay, "45.00", null, Page(line))!.ScaledValue);

    [Fact]
    public void DashBetweenLabelAndAmountAfterANumberIsNotAMinus() =>
        Assert.Equal(450_000, SourceVerifier.Verify(NetPay, "45.00", null, Page("Invoice 1001 - $45.00"))!.ScaledValue);

    [Fact]
    public void PrefersTheQuotedLine()
    {
        var match = SourceVerifier.Verify(NetPay, "50.00", "Fee 50.00", Page("Credit 50.00\nFee 50.00"));
        Assert.Equal("Fee 50.00", match!.SourceLine);
    }

    [Fact]
    public void ChunksOnLineBoundaries()
    {
        var chunks = TextChunker.Chunk(Page("aaaa\nbbbb\ncccc"), 10).ToList();
        Assert.Equal(["aaaa\nbbbb\n", "cccc\n"], chunks);
    }
}
