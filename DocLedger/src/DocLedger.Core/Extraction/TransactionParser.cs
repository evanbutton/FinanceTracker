using System.Globalization;
using System.Text.RegularExpressions;
using DocLedger.Core.Models;

namespace DocLedger.Core.Extraction;

public sealed record ParsedTransaction(
    string Account, DateOnly Date, string Description, long ScaledAmount, bool IsCredit);

/// <summary>
/// Reads activity rows straight from the statement text, no model involved. A row is
/// "date description amount balance" under an account heading. Debit or credit is worked out from
/// how the running balance moved, so a row that doesn't add up is skipped rather than guessed.
/// </summary>
public static partial class TransactionParser
{
    // Edit these to match the headings on your statements.
    public static readonly string[] Accounts =
        ["Primary Savings", "Advantage Checking", "Reserve Line of Credit", "Recreational"];

    // On a line of credit the balance is money owed, so it moves the opposite way.
    private const string CreditLine = "Reserve Line of Credit";

    private const string Money = @"\(?-?\$?[\d,]*\d\.\d{2}\)?-?";

    [GeneratedRegex($@"^(?<m>\d{{1,2}})/(?<d>\d{{1,2}})(/\d{{2,4}})?\s+(?<desc>.+?)\s+(?<amount>{Money})\s+(?<balance>{Money})$")]
    private static partial Regex Row();

    [GeneratedRegex($@"^Beginning Balance\s+(?<balance>{Money})$", RegexOptions.IgnoreCase)]
    private static partial Regex Opening();

    [GeneratedRegex(@"Statement Period:?\s*(?<from>\d{1,2}/\d{1,2}/\d{4})\s*(-|–|to|through)\s*(?<to>\d{1,2}/\d{1,2}/\d{4})", RegexOptions.IgnoreCase)]
    private static partial Regex Period();

    public static IReadOnlyList<ParsedTransaction> Parse(IReadOnlyList<PdfPage> pages)
    {
        var lines = pages.SelectMany(p => p.Text.Split('\n')).Select(SourceVerifier.Normalize).ToList();

        var period = lines.Select(l => Period().Match(l)).FirstOrDefault(m => m.Success);
        if (period is null
            || ValueParser.ParseDate(period.Groups["from"].Value) is not { } from
            || ValueParser.ParseDate(period.Groups["to"].Value) is not { } to)
            return [];

        List<ParsedTransaction> result = [];
        string? account = null;
        long? balance = null;

        foreach (var line in lines)
        {
            // A heading is the account name, optionally followed by a number or "(continued)".
            var heading = Accounts.FirstOrDefault(a =>
                line.StartsWith(a, StringComparison.OrdinalIgnoreCase)
                && Regex.IsMatch(line[a.Length..], @"^(\s*[-#(].*)?$"));
            if (heading is not null)
            {
                if (heading != account) balance = null;
                account = heading;
                continue;
            }

            if (account is null)
                continue;

            if (Opening().Match(line) is { Success: true } opening)
            {
                balance = ValueParser.ParseScaled(opening.Groups["balance"].Value);
                continue;
            }

            var row = Row().Match(line);
            if (!row.Success
                || ValueParser.ParseScaled(row.Groups["amount"].Value) is not { } amount
                || ValueParser.ParseScaled(row.Groups["balance"].Value) is not { } next)
                continue;

            var previous = balance;
            balance = next;
            amount = Math.Abs(amount);
            if (previous is null || amount == 0 || Math.Abs(next - previous.Value) != amount)
                continue;

            var month = int.Parse(row.Groups["m"].Value, CultureInfo.InvariantCulture);
            var day = int.Parse(row.Groups["d"].Value, CultureInfo.InvariantCulture);
            // Statements can span New Year: a month after the end month belongs to the starting year.
            var year = month > to.Month ? from.Year : to.Year;
            if (month is < 1 or > 12 || day < 1 || day > DateTime.DaysInMonth(year, month))
                continue;

            var increased = next > previous.Value;
            result.Add(new ParsedTransaction(
                account, new DateOnly(year, month, day), row.Groups["desc"].Value, amount,
                IsCredit: account == CreditLine ? !increased : increased));
        }

        return result;
    }
}
