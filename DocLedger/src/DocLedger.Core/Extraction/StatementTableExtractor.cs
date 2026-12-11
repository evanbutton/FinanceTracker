using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace DocLedger.Core.Extraction;

/// <summary>A word and where it sits on the page. Baseline grows upwards, as in PDF coordinates.</summary>
public sealed record PositionedWord(string Text, double Left, double Right, double Baseline);

public sealed record TableRow(
    string File, int Page, string StatementPeriod, string Account, string Date, string Description,
    IReadOnlyDictionary<string, decimal> Amounts, string Check);

/// <summary>
/// Tabula-style "stream" extraction for statements: words at the same height make a row, and their
/// horizontal position decides the column. Column names come from each table's own header row.
/// </summary>
public static partial class StatementTableExtractor
{
    private const double SameLine = 3; // PDF points
    private const double CellGap = 8;

    private static readonly string[] HeaderWords =
        ["amount", "debit", "debits", "credit", "credits", "balance", "withdrawal", "withdrawals", "deposit", "deposits"];

    [GeneratedRegex(@"^\d{1,2}[/-]\d{1,2}([/-]\d{2,4})?$")]
    private static partial Regex Date();

    [GeneratedRegex(@"^\(?-?\$?-?(\d{1,3}(,\d{3})*|\d+)\.\d{2}\)?-?$")]
    private static partial Regex Money();

    [GeneratedRegex(@"(\d{1,2}/\d{1,2}/\d{2,4})\s*(?:-|–|to|through)\s*(\d{1,2}/\d{1,2}/\d{2,4})")]
    private static partial Regex Period();

    [GeneratedRegex(@"^(beginning|opening|previous|starting) balance", RegexOptions.IgnoreCase)]
    private static partial Regex Opening();

    [GeneratedRegex(@"(ending|closing|new) balance|^total", RegexOptions.IgnoreCase)]
    private static partial Regex Closing();

    public static IReadOnlyList<TableRow> Extract(string file, IReadOnlyList<IReadOnlyList<PositionedWord>> pages)
    {
        List<TableRow> result = [];
        var period = "";
        var account = "";
        List<(string Name, double Right)> columns = [];
        decimal? previous = null;

        for (var page = 0; page < pages.Count; page++)
        {
            foreach (var row in Rows(pages[page]))
            {
                var line = string.Join(' ', row.Select(w => w.Text));

                if (period == "" && Period().Match(line) is { Success: true } found)
                    period = $"{found.Groups[1].Value} - {found.Groups[2].Value}";

                var heading = TransactionParser.Accounts.FirstOrDefault(a =>
                    Regex.IsMatch(line, $@"^{Regex.Escape(a)}(\s*[-#(].*)?$", RegexOptions.IgnoreCase));
                if (heading is not null)
                {
                    if (heading != account)
                    {
                        account = heading;
                        previous = null;
                    }
                    continue;
                }

                var labels = row.Select(w => w.Text.ToLowerInvariant().Trim(':', '(', ')')).ToList();
                if (labels.Contains("date") && labels.Intersect(HeaderWords).Any())
                {
                    // Numbers are right-aligned under their headers, so remember each right edge.
                    columns = Cells(row)
                        .Where(c => c.Text.ToLowerInvariant().Split(' ').Intersect(HeaderWords).Any())
                        .Select(c => (c.Text, c.Right))
                        .ToList();
                    continue;
                }

                if (columns.Count == 0)
                    continue;

                var words = JoinDollarSigns(row);
                var amounts = words.Where(w => Money().IsMatch(w.Text)).ToList();
                var date = Date().IsMatch(words[0].Text) ? words[0].Text : "";
                var opening = Opening().IsMatch(line);
                if (amounts.Count == 0 || (date == "" && !opening && !Closing().IsMatch(line)))
                    continue;

                var values = new Dictionary<string, decimal>();
                foreach (var word in amounts)
                {
                    if (Number(word.Text) is { } value)
                        values[columns.MinBy(c => Math.Abs(c.Right - word.Right)).Name] = value;
                }

                // Check each row against the running balance, which catches most OCR misreads.
                var balance = values.Where(v => IsBalance(v.Key)).Select(v => (decimal?)v.Value).FirstOrDefault();
                var moved = values.Where(v => !IsBalance(v.Key)).Select(v => v.Value).ToList();
                var check = "";
                if (date != "")
                {
                    check = previous is { } before && balance is { } after && moved.Count == 1
                        ? Math.Abs(after - before) == Math.Abs(moved[0]) ? "ok" : "CHECK"
                        : "unverified";
                    previous = balance;
                }
                else if (opening)
                {
                    previous = balance;
                }

                var description = string.Join(' ',
                    words.Where(w => !amounts.Contains(w) && w.Text != date).Select(w => w.Text));
                result.Add(new TableRow(file, page + 1, period, account, date, description, values, check));
            }
        }

        return result;
    }

    public static string ToCsv(IReadOnlyList<TableRow> rows)
    {
        var columns = rows.SelectMany(r => r.Amounts.Keys).Distinct().ToList();
        var csv = new StringBuilder();

        void Line(IEnumerable<string> cells) => csv.Append(string.Join(',', cells.Select(Quote))).Append("\r\n");

        Line(["file", "page", "statement_period", "account", "date", "description",
            .. columns.Select(Safe), "check"]);
        foreach (var r in rows)
        {
            Line([Safe(r.File), r.Page.ToString(CultureInfo.InvariantCulture), r.StatementPeriod, r.Account,
                r.Date, Safe(r.Description),
                .. columns.Select(c => r.Amounts.TryGetValue(c, out var v) ? v.ToString(CultureInfo.InvariantCulture) : ""),
                r.Check]);
        }

        return csv.ToString();
    }

    private static string Quote(string cell) =>
        cell.IndexOfAny([',', '"', '\r', '\n']) < 0 ? cell : $"\"{cell.Replace("\"", "\"\"")}\"";

    // Text from a PDF must not be run as a formula when the CSV is opened in a spreadsheet.
    private static string Safe(string text) =>
        text.Length > 0 && "=+-@\t".Contains(text[0]) ? "'" + text : text;

    private static bool IsBalance(string column) => column.Contains("balance", StringComparison.OrdinalIgnoreCase);

    private static decimal? Number(string text)
    {
        var digits = new string(text.Where(c => char.IsAsciiDigit(c) || c == '.').ToArray());
        if (!decimal.TryParse(digits, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value))
            return null;
        return text.Contains('-') || text.StartsWith('(') ? -value : value;
    }

    /// <summary>Words grouped into visual rows, top to bottom, each sorted left to right.</summary>
    private static IEnumerable<List<PositionedWord>> Rows(IReadOnlyList<PositionedWord> words)
    {
        List<List<PositionedWord>> rows = [];
        foreach (var word in words.OrderByDescending(w => w.Baseline))
        {
            if (rows.Count > 0 && rows[^1][0].Baseline - word.Baseline <= SameLine)
                rows[^1].Add(word);
            else
                rows.Add([word]);
        }

        return rows.Select(r => r.OrderBy(w => w.Left).ToList());
    }

    /// <summary>Merges neighbouring words into cells; a wide space starts a new cell.</summary>
    private static List<PositionedWord> Cells(List<PositionedWord> row)
    {
        List<PositionedWord> cells = [];
        foreach (var word in row)
        {
            if (cells.Count > 0 && word.Left - cells[^1].Right < CellGap)
                cells[^1] = cells[^1] with { Text = $"{cells[^1].Text} {word.Text}", Right = word.Right };
            else
                cells.Add(word);
        }

        return cells;
    }

    private static List<PositionedWord> JoinDollarSigns(List<PositionedWord> row)
    {
        List<PositionedWord> words = [];
        foreach (var word in row)
        {
            if (words.Count > 0 && words[^1].Text is "$" or "-$")
                words[^1] = words[^1] with { Text = words[^1].Text + word.Text, Right = word.Right };
            else
                words.Add(word);
        }

        return words;
    }
}
