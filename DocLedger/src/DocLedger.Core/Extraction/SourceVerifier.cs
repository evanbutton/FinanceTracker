using System.Text.RegularExpressions;
using DocLedger.Core.Entities;
using DocLedger.Core.Models;

namespace DocLedger.Core.Extraction;

/// <summary>
/// Guards against the model inventing or altering values: a value is accepted only if it appears,
/// whole, on a line of the PDF's own text. The sign, source line and page come from the PDF.
/// </summary>
public static partial class SourceVerifier
{
    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();

    [GeneratedRegex(@"\d[\d,]*(\.\d+)?|\.\d+")]
    private static partial Regex NumberCore();

    public static string Normalize(string text) => Whitespace().Replace(text, " ").Trim();

    public static FieldMatch? Verify(
        FieldSpec field, string value, string? quotedLine, IReadOnlyList<PdfPage> pages)
    {
        var numeric = field.Kind is FieldKind.Money or FieldKind.Number;
        var needle = numeric ? NumberCore().Match(value).Value : Normalize(value);
        if (needle.Length == 0)
            return null;

        // Whole-token match, so "120.00" is not found inside "1,120.00" or "120.005".
        var pattern = numeric
            ? $@"(?<![\p{{L}}\d])(?<!\d[.,]){Regex.Escape(needle)}(?![\p{{L}}\d])(?![.,]\d)"
            : $@"(?<![\p{{L}}\d]){Regex.Escape(needle)}(?![\p{{L}}\d])";

        var quoted = quotedLine is null ? "" : Normalize(quotedLine);
        var best = pages
            .SelectMany(p => p.Text.Split('\n').Select(line => (p.Number, Line: Normalize(line))))
            .Select(x => (x.Number, x.Line, Match: Regex.Match(x.Line, pattern, RegexOptions.IgnoreCase)))
            .Where(x => x.Match.Success)
            // The same amount can appear twice; prefer the line the model quoted, then one naming the field.
            .OrderByDescending(x => quoted.Length > 0 && x.Line.Equals(quoted, StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(x => x.Line.Contains(field.Name, StringComparison.OrdinalIgnoreCase))
            .FirstOrDefault();

        if (best.Line is null)
            return null;

        var raw = numeric ? WithSign(best.Line, best.Match) : best.Match.Value;
        long? scaled = numeric ? ValueParser.ParseScaled(raw) : null;
        DateOnly? date = field.Kind == FieldKind.Date ? ValueParser.ParseDate(raw) : null;

        if ((numeric && scaled is null) || (field.Kind == FieldKind.Date && date is null))
            return null;

        return new FieldMatch(field.Id, raw, best.Line, best.Number, scaled, date);
    }

    /// <summary>Picks up "-", "-$", "(…)" and trailing-minus notation around a matched number.</summary>
    private static string WithSign(string line, Match match)
    {
        var before = line[..match.Index];
        var after = line[(match.Index + match.Length)..];

        var parenthesized = Regex.IsMatch(before, @"\(\s*\$?\s*$") && Regex.IsMatch(after, @"^\s*\)");
        if (parenthesized)
            return $"({match.Value})";

        var leadingMinus = Regex.IsMatch(before, @"(^|[\s:$])[-−]\s*\$?\s*$") && !Regex.IsMatch(before, @"\d\s+[-−]\s+\$?$");
        var trailingMinus = Regex.IsMatch(after, @"^[-−](?![\d$])");
        return leadingMinus || trailingMinus ? $"-{match.Value}" : match.Value;
    }
}
