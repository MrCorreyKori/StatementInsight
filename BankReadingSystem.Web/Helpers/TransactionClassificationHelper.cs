using System.Text;
using System.Text.RegularExpressions;

namespace BankReadingSystem.Web.Helpers;

public static class TransactionClassificationHelper
{
    private static readonly string[] ChargeMarkers =
    [
        "IMPS SC",
        "SC NEFT",
        "SERVICE CHARGE",
        "GUARANTEE",
        "LC",
        "GST",
        "CHARGE",
        "CHARGES"
    ];

    public static bool IsBankCharge(string value)
        => ChargeMarkers.Any(marker => value.Contains(marker, StringComparison.OrdinalIgnoreCase));

    public static string GetMode(string[] tokens)
    {
        var knownMode = tokens.FirstOrDefault(t => Regex.IsMatch(t, "^(IMPS|NEFT|RTGS|UPI|ATM|ACH|IB)$", RegexOptions.IgnoreCase));
        if (knownMode is not null)
        {
            return knownMode.ToUpperInvariant();
        }

        return tokens.FirstOrDefault(t => Regex.IsMatch(t, "^[A-Z]{2,}$")) ?? "OTHER";
    }

    public static string NormalizeNarration(string narration)
    {
        var normalized = Regex.Replace(narration.Trim(), @"\s+", " ");
        return Regex.Replace(normalized, @"(?<=[A-Za-z0-9])(?=Payment\b)", " ", RegexOptions.IgnoreCase);
    }

    public static string BuildFallbackReference(DateTime date, string narration, decimal debit, decimal credit)
    {
        var source = $"{date:yyyyMMdd}|{narration}|{debit}|{credit}";
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(source)))[..16];
    }
}
