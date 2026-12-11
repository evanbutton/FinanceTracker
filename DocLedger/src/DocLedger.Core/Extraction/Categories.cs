using System.Text.RegularExpressions;

namespace DocLedger.Core.Extraction;

public static class Categories
{
    public const string Other = "Other";

    public static readonly string[] MoneyIn =
        ["Paycheck", "Direct Deposit", "Transfer", "Interest & Dividends", "Deposit", "Loan Payment", "Refund", Other];

    public static readonly string[] MoneyOut =
    [
        "Housing", "Groceries", "Restaurants", "Utilities", "Shopping", "Transfer", "Transportation",
        "Health", "Entertainment", "Withdrawal", "Credit Advance", "Fees", Other
    ];

    // First match wins, so specific phrases come before general words. Add your own merchants here.
    private static readonly (bool? Credit, string Category, string Pattern)[] Rules =
    [
        (null,  "Transfer",             @"transfer|xfer|zelle|venmo"),
        (true,  "Paycheck",             @"payroll|paycheck|salary"),
        (true,  "Direct Deposit",       @"direct dep"),
        (true,  "Interest & Dividends", @"dividend|interest"),
        (true,  "Refund",               @"refund|reversal"),
        (true,  "Loan Payment",         @"payment received|loan payment"),
        (true,  "Deposit",              @"deposit"),
        (false, "Credit Advance",       @"advance"),
        (false, "Fees",                 @"\bfees?\b|overdraft|service charge"),
        (false, "Withdrawal",           @"\batm\b|withdrawal"),
        (false, "Housing",              @"\brent\b|mortgage|\bhoa\b"),
        (false, "Groceries",            @"grocer|supermarket|safeway|trader joe|whole foods|fred meyer|new seasons"),
        (false, "Restaurants",          @"restaurant|cafe|coffee|pizza|taco|grill|diner|brewing|doordash"),
        (false, "Utilities",            @"utility|utilities|electric|\bwater\b|natural gas|internet|comcast|xfinity|wireless"),
        (false, "Transportation",       @"fuel|gas station|chevron|shell oil|trimet|\buber\b|\blyft\b|parking"),
        (false, "Health",               @"pharmacy|clinic|dental|medical|optical"),
        (false, "Entertainment",        @"netflix|spotify|cinema|theat(er|re)|\bsteam\b"),
        (false, "Shopping",             @"shop|store|amazon|target|costco|market")
    ];

    public static string? Match(string description, bool isCredit) =>
        Rules.FirstOrDefault(r => (r.Credit is null || r.Credit == isCredit)
            && Regex.IsMatch(description, r.Pattern, RegexOptions.IgnoreCase)).Category;
}
