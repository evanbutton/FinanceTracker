using System.Globalization;

namespace DocLedger.Core.Extraction;

/// <summary>Turns text from a US-formatted document into typed values. Deterministic: the model never does math.</summary>
public static class ValueParser
{
    public const decimal Scale = 10_000m;

    private static readonly string[] DateFormats =
    [
        "yyyy-MM-dd", "M/d/yyyy", "M/d/yy", "M-d-yyyy",
        "MMMM d, yyyy", "MMM d, yyyy", "MMMM d yyyy", "MMM d yyyy",
        "d MMMM yyyy", "d MMM yyyy", "d-MMM-yyyy"
    ];

    public static long? ParseScaled(string text)
    {
        var s = text.Trim();
        var negative = s.Contains('-') || (s.StartsWith('(') && s.EndsWith(')'));
        var digits = new string(s.Where(c => char.IsAsciiDigit(c) || c == '.').ToArray());

        if (!decimal.TryParse(digits, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value)
            || value > 100_000_000_000_000m)
            return null;

        return (long)decimal.Round((negative ? -value : value) * Scale);
    }

    public static decimal FromScaled(long scaled) => scaled / Scale;

    public static DateOnly? ParseDate(string text) =>
        DateOnly.TryParseExact(text.Trim(), DateFormats, CultureInfo.InvariantCulture,
            DateTimeStyles.AllowWhiteSpaces, out var date)
            ? date
            : null;
}
