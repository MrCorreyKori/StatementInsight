using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using BankReadingSystem.Web.Helpers;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using UglyToad.PdfPig;

namespace BankReadingSystem.Web.Services;

public interface IStatementParserService
{
    Task<ParsedStatement> ParseAsync(IFormFile file, CancellationToken cancellationToken = default);
}

public class StatementParserService : IStatementParserService
{
    private static readonly Regex TransactionBoundaryRegex = new(@"\d{2}-\d{2}-\d{4}\s+\d{2}:\d{2}:\d{2}", RegexOptions.Compiled);
    private static readonly Regex TransactionRowRegex = new(@"^\d{2}-\d{2}-\d{4}\s+\d{2}:\d{2}:\d{2}", RegexOptions.Compiled);
    private static readonly Regex TransactionRegex = new(@"^\s*(?<date>\d{2}-\d{2}-\d{4})\s+(?<time>\d{2}:\d{2}:\d{2})\s*(?:(?<value>\d{2}\s+[A-Za-z]{3}\s+\d{4})\s*)?(?<rest>.+)$", RegexOptions.Compiled);
    private const string MoneyPattern = @"(?:0|[1-9]\d*|[1-9]\d{0,2},\d{3}|[1-9]\d{0,1}(?:,\d{2})+,\d{3})\.\d{2}";
    private static readonly Regex MoneyTokenRegex = new($"^{MoneyPattern}$", RegexOptions.Compiled);
    private static readonly Regex MoneySuffixRegex = new($"(?<money>{MoneyPattern})$", RegexOptions.Compiled);
    private static readonly Regex BranchCodeRegex = new(@"^\d{2,4}$", RegexOptions.Compiled);
    private const string TransactionDateFormat = "dd-MM-yyyy HH:mm:ss";
    private const string ValueDateFormat = "dd MMM yyyy";
    private readonly ILogger<StatementParserService> _logger;

    public StatementParserService(ILogger<StatementParserService> logger)
    {
        _logger = logger;
    }

    public async Task<ParsedStatement> ParseAsync(IFormFile file, CancellationToken cancellationToken = default)
    {
        await using var memoryStream = new MemoryStream();
        await file.CopyToAsync(memoryStream, cancellationToken);
        memoryStream.Position = 0;

        var text = ExtractText(memoryStream);
        var transactions = ParseTransactions(text, _logger);

        if (transactions.Count == 0)
        {
            throw new InvalidOperationException("No transactions were found in the PDF statement. Please verify this is a Canara Bank statement.");
        }

        return new ParsedStatement
        {
            StatementFromDate = transactions.Min(t => t.TransactionDate),
            StatementToDate = transactions.Max(t => t.TransactionDate),
            Transactions = transactions
        };
    }

    private static string ExtractText(Stream stream)
    {
        var builder = new StringBuilder();
        using var document = PdfDocument.Open(stream);
        foreach (var page in document.GetPages())
        {
            builder.AppendLine(page.Text);
        }

        return builder.ToString();
    }

    internal static List<string> BuildRows(string text)
    {
        var preparedText = TransactionBoundaryRegex.Replace(text, "\n$0");

        var candidates = preparedText.Split(
            '\n',
            StringSplitOptions.RemoveEmptyEntries);

        var rows = new List<string>();
        var current = new StringBuilder();

        foreach (var candidate in candidates.Select(x => x.Trim()).Where(x => !string.IsNullOrWhiteSpace(x)))
        {
            if (TransactionRowRegex.IsMatch(candidate))
            {
                AddCurrentRow(rows, current);
                current.Append(candidate);
                continue;
            }

            if (current.Length > 0)
            {
                current.AppendLine().Append(candidate);
            }
        }

        AddCurrentRow(rows, current);

        return rows;
    }

    internal static List<ParsedTransaction> ParseTransactions(string text)
        => ParseTransactions(text, logger: null);

    private static List<ParsedTransaction> ParseTransactions(string text, ILogger? logger)
    {
        var rows = BuildRows(text);
        var transactions = new List<ParsedTransaction>();
        var skipped = 0;
        decimal? previousBalance = null;

        foreach (var row in rows)
        {
            var transaction = TryParseTransaction(row, logger, previousBalance);
            if (transaction is null)
            {
                skipped++;
                continue;
            }

            transactions.Add(transaction);
            previousBalance = transaction.Balance;
        }

        logger?.LogInformation(
            "Transaction parse summary: Candidates={Candidates}, Skipped={Skipped}, Parsed={Parsed}",
            rows.Count,
            skipped,
            transactions.Count);

        return transactions;
    }

    internal static ParsedTransaction? TryParseTransaction(string row)
        => TryParseTransaction(row, logger: null);

    private static ParsedTransaction? TryParseTransaction(string row, ILogger? logger, decimal? previousBalance = null)
    {
        if (!TransactionRowRegex.IsMatch(row))
        {
            LogSkippingNonTransactionRow(logger, row);
            return null;
        }

        var transactionMatch = TransactionRegex.Match(row);
        if (!transactionMatch.Success
            || !TryParseTransactionDate(transactionMatch.Groups["date"].Value, transactionMatch.Groups["time"].Value, out var transactionDate))
        {
            LogSkippingNonTransactionRow(logger, row);
            return null;
        }

        var valueDateGroup = transactionMatch.Groups["value"];
        var valueDate = transactionDate.Date;
        if (valueDateGroup.Success && !TryParseValueDate(valueDateGroup.Value, out valueDate))
        {
            LogSkippingNonTransactionRow(logger, row);
            return null;
        }

        var rest = transactionMatch.Groups["rest"].Value.Trim();
        logger?.LogInformation(
            "TRANSACTION CANDIDATE | {Row}",
            row);

        if (!LooksLikeTransactionContent(rest))
        {
            logger?.LogWarning(
                """
                Skipping row because LooksLikeTransactionContent returned false:
                {Row}
                """,
                row);
            return null;
        }

        logger?.LogDebug(
            """
            RAW ROW:
            {Row}

            REST:
            {Rest}
            """,
            row,
            rest);

        var amountColumns = ParseAmountColumns(rest, row, logger, previousBalance);
        if (amountColumns is null)
        {
            LogSkippingNonTransactionRow(logger, row);
            return null;
        }

        var balance = amountColumns.Balance;
        var transactionAmount = amountColumns.TransactionAmount;
        var debit = 0m;
        var credit = 0m;
        var details = TransactionClassificationHelper.NormalizeNarration(amountColumns.Details);
        var isCharge = TransactionClassificationHelper.IsBankCharge(details);
        var mode = string.Empty;

        if (isCharge)
        {
            debit = transactionAmount;
            mode = "Bank Charge";
        }
        else if (IsCredit(details))
        {
            credit = transactionAmount;
        }
        else if (IsDebit(details))
        {
            debit = transactionAmount;
        }
        else
        {
            LogSkippingNonTransactionRow(logger, row);
            return null;
        }

        var tokens = details.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        mode = string.IsNullOrWhiteSpace(mode) ? TransactionClassificationHelper.GetMode(tokens) : mode;
        var reference = ExtractReferenceNumber(details)
                        ?? TransactionClassificationHelper.BuildFallbackReference(transactionDate, details, debit, credit);

        var parsedTransaction = new ParsedTransaction
        {
            TransactionDate = transactionDate,
            ValueDate = valueDate,
            ReferenceNumber = reference,
            Narration = details,
            Mode = mode,
            DebitAmount = debit,
            CreditAmount = credit,
            Balance = balance,
            IsCharge = isCharge
        };

        logger?.LogInformation(
            "Parsed transaction: Date={Date}, Debit={Debit}, Credit={Credit}, Balance={Balance}, Mode={Mode}, Charge={Charge}, Narration={Narration}",
            parsedTransaction.TransactionDate,
            parsedTransaction.DebitAmount,
            parsedTransaction.CreditAmount,
            parsedTransaction.Balance,
            parsedTransaction.Mode,
            parsedTransaction.IsCharge,
            parsedTransaction.Narration);

        return parsedTransaction;
    }

    private static void AddCurrentRow(List<string> rows, StringBuilder current)
    {
        if (current.Length == 0)
        {
            return;
        }

        var row = TrimStatementArtifacts(current.ToString().Trim());
        if (!string.IsNullOrWhiteSpace(row) && TransactionRowRegex.IsMatch(row) && !IsStatementNoise(row))
        {
            rows.Add(row);
        }

        current.Clear();
    }

    private static string TrimStatementArtifacts(string row)
    {
        var artifactMarkers = new[]
        {
            "Page ",
            "Txn Date",
            "Value Date",
            "DebitCreditBalance",
            "Disclaimer",
            "END OF STATEMENT"
        };

        var artifactIndex = artifactMarkers
            .Select(marker => row.IndexOf(marker, StringComparison.OrdinalIgnoreCase))
            .Where(index => index > 0)
            .DefaultIfEmpty(-1)
            .Min();

        return artifactIndex > 0 ? row[..artifactIndex].TrimEnd() : row;
    }

    private static bool IsStatementNoise(string row)
    {
        return row.StartsWith("Page ", StringComparison.OrdinalIgnoreCase)
               || row.Contains("Txn Date", StringComparison.OrdinalIgnoreCase)
               || row.Contains("Value Date", StringComparison.OrdinalIgnoreCase)
               || row.Contains("DebitCreditBalance", StringComparison.OrdinalIgnoreCase)
               || row.Contains("Disclaimer", StringComparison.OrdinalIgnoreCase)
               || row.Contains("END OF STATEMENT", StringComparison.OrdinalIgnoreCase);
    }

    private static bool TryParseTransactionDate(string date, string time, out DateTime transactionDate)
        => DateTime.TryParseExact($"{date} {time}", TransactionDateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out transactionDate);

    private static bool TryParseValueDate(string value, out DateTime valueDate)
        => DateTime.TryParseExact(value, ValueDateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out valueDate);

    private static bool IsCredit(string value)
        => Regex.IsMatch(value, @"(^|[\s\-/])(CR|CREDIT)([\s\-/]|$)", RegexOptions.IgnoreCase);

    private static bool IsDebit(string value)
    {
        return Regex.IsMatch(
                   value,
                   @"(^|[\s\-/])(DR|DEBIT)([\s\-/]|$)",
                   RegexOptions.IgnoreCase)
               || value.Contains("NACH", StringComparison.OrdinalIgnoreCase)
               || value.Contains("CCPS", StringComparison.OrdinalIgnoreCase);
    }

    private static bool LooksLikeTransactionContent(string rest)
    {
        return rest.Contains("NEFT", StringComparison.OrdinalIgnoreCase)
               || rest.Contains("IMPS", StringComparison.OrdinalIgnoreCase)
               || rest.Contains("UPI", StringComparison.OrdinalIgnoreCase)
               || rest.Contains("RTGS", StringComparison.OrdinalIgnoreCase)
               || rest.Contains("IB-", StringComparison.OrdinalIgnoreCase)
               || rest.Contains("NACH", StringComparison.OrdinalIgnoreCase)
               || rest.Contains("CCPS", StringComparison.OrdinalIgnoreCase)
               || rest.Contains("SC ", StringComparison.OrdinalIgnoreCase)
               || rest.Contains("GUARANTEE", StringComparison.OrdinalIgnoreCase)
               || rest.Contains("GST", StringComparison.OrdinalIgnoreCase)
               || rest.Contains("LC", StringComparison.OrdinalIgnoreCase)
               || rest.Contains("CHARGE", StringComparison.OrdinalIgnoreCase)
               || rest.Contains("CHARGES", StringComparison.OrdinalIgnoreCase)
               || rest.Contains("CR", StringComparison.OrdinalIgnoreCase)
               || rest.Contains("DR", StringComparison.OrdinalIgnoreCase);
    }

    private static ExtractedAmountColumns? ExtractAmountAndBranch(string value, string balance, ILogger? logger, decimal? previousBalance)
    {
        var knownBranchExtraction = ExtractKnownBranchAmount(value, balance, logger, previousBalance);
        if (knownBranchExtraction is not null)
        {
            return knownBranchExtraction;
        }

        var candidates = new List<ExtractedAmountColumns>();

        for (var index = 0; index < value.Length; index++)
        {
            var amount = value[index..].TrimStart();

            if (!IsMoney(amount))
            {
                continue;
            }

            var prefix = value[..index].TrimEnd();

            for (var branchLength = 2; branchLength <= 4; branchLength++)
            {
                if (prefix.Length < branchLength)
                {
                    continue;
                }

                var branch = prefix[^branchLength..];

                if (!IsBranchCode(branch))
                {
                    continue;
                }

                candidates.Add(
                    new ExtractedAmountColumns(
                        Details: prefix[..^branchLength].TrimEnd(),
                        BranchCode: branch,
                        TransactionAmount: amount));
            }
        }

        return candidates
            .OrderBy(candidate => GetBranchPreference(candidate.BranchCode, value))
            .ThenBy(candidate => candidate.BranchCode.Length)
            .FirstOrDefault();
    }
    private static AmountColumns? ParseAmountColumns(string rest, string row, ILogger? logger, decimal? previousBalance)
    {
        var tokens = rest.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length >= 3
            && IsMoney(tokens[^1])
            && IsMoney(tokens[^2])
            && IsBranchCode(tokens[^3]))
        {
            var details = string.Join(' ', tokens[..^3]);
            var whitespaceColumns = new AmountColumns(
                Balance: ParseAmount(tokens[^1], row),
                TransactionAmount: ParseAmount(tokens[^2], row),
                BranchCode: tokens[^3],
                Details: details);

            LogExtractedAmountColumns(
                logger,
                parsingPath: "WhitespaceToken",
                narration: whitespaceColumns.Details,
                branchCode: whitespaceColumns.BranchCode,
                transactionAmount: tokens[^2],
                balance: tokens[^1]);

            return whitespaceColumns;
        }

        var withoutBalance = rest.TrimEnd();
        var balanceMatch = MoneySuffixRegex.Match(withoutBalance);
        if (!balanceMatch.Success)
        {
            return null;
        }

        var balanceText = balanceMatch.Groups["money"].Value;
        logger?.LogInformation(
            """
            Balance extraction:
            RawValue={RawValue}
            MatchedBalance={MatchedBalance}
            RemainingValue={RemainingValue}
            """,
            withoutBalance,
            balanceText,
            withoutBalance[..balanceMatch.Index].TrimEnd());

        withoutBalance = withoutBalance[..balanceMatch.Index].TrimEnd();

        var amountColumns = ExtractAmountAndBranch(withoutBalance, balanceText, logger, previousBalance);
        if (amountColumns is null)
        {
            return null;
        }

        LogExtractedAmountColumns(
            logger,
            parsingPath: "GluedTailFallback",
            narration: amountColumns.Details,
            branchCode: amountColumns.BranchCode,
            transactionAmount: amountColumns.TransactionAmount,
            balance: balanceText);

        return new AmountColumns(
            Balance: ParseAmount(balanceText, row),
            TransactionAmount: ParseAmount(amountColumns.TransactionAmount, row),
            BranchCode: amountColumns.BranchCode,
            Details: amountColumns.Details);
    }

    private static void LogExtractedAmountColumns(
        ILogger? logger,
        string parsingPath,
        string narration,
        string branchCode,
        string transactionAmount,
        string balance)
    {
        logger?.LogInformation(
            """
            Extracted:
            ParsingPath={ParsingPath}
            Narration={Narration}
            Branch={Branch}
            Amount={Amount}
            Balance={Balance}
            """,
            parsingPath,
            TransactionClassificationHelper.NormalizeNarration(narration),
            branchCode,
            transactionAmount,
            balance);
    }

    private static bool IsMoney(string token)
        => MoneyTokenRegex.IsMatch(token);

    private static bool IsBranchCode(string token)
        => BranchCodeRegex.IsMatch(token);

    private static int GetBranchPreference(string branchCode, string value)
    {
        if (value.Contains("NEFT", StringComparison.OrdinalIgnoreCase)
            && IsCredit(value)
            && branchCode == "33")
        {
            return 0;
        }

        if ((value.Contains("IMPS", StringComparison.OrdinalIgnoreCase)
             || value.Contains("IB-", StringComparison.OrdinalIgnoreCase))
            && branchCode == "33")
        {
            return 0;
        }

        if (value.Contains("NACH", StringComparison.OrdinalIgnoreCase)
            && branchCode == "249")
        {
            return 0;
        }

        if (value.Contains("CCPS", StringComparison.OrdinalIgnoreCase)
            && branchCode == "7378")
        {
            return 0;
        }

        if ((value.Contains("NEFT", StringComparison.OrdinalIgnoreCase)
             || value.Contains("SC ", StringComparison.OrdinalIgnoreCase))
            && branchCode == "249")
        {
            return 0;
        }

        return 1;
    }
    private static ExtractedAmountColumns? ExtractKnownBranchAmount(string value, string balance, ILogger? logger, decimal? previousBalance)
    {
        if (value.Contains("IMPS", StringComparison.OrdinalIgnoreCase)
            || value.Contains("IB-", StringComparison.OrdinalIgnoreCase))
        {
            var impsExtraction = ExtractBranchAmount(value, "33", balance, logger, previousBalance);
            if (impsExtraction is not null)
            {
                return impsExtraction;
            }
        }

        if (value.Contains("NACH", StringComparison.OrdinalIgnoreCase))
        {
            var nachExtraction = ExtractBranchAmount(value, "249", balance, logger, previousBalance);
            if (nachExtraction is not null)
            {
                return nachExtraction;
            }
        }

        if (value.Contains("CCPS", StringComparison.OrdinalIgnoreCase))
        {
            var ccpsExtraction = ExtractBranchAmount(value, "7378", balance, logger, previousBalance);
            if (ccpsExtraction is not null)
            {
                return ccpsExtraction;
            }
        }

        if (value.Contains("NEFT", StringComparison.OrdinalIgnoreCase)
            || value.Contains("SC ", StringComparison.OrdinalIgnoreCase))
        {
            var neftExtraction = ExtractBranchAmount(value, "249", balance, logger, previousBalance);
            if (neftExtraction is not null)
            {
                return neftExtraction;
            }
        }

        return null;
    }
    private static ExtractedAmountColumns? ExtractBranchAmount(
     string value,
     string branchCode,
     string balance,
     ILogger? logger,
     decimal? previousBalance)
    {
        var searchStart = value.Length - branchCode.Length;

        while (searchStart >= 0)
        {
            var branchIndex = value.LastIndexOf(
                branchCode,
                searchStart,
                StringComparison.Ordinal);

            if (branchIndex < 0)
            {
                break;
            }

            var details = value[..branchIndex].Trim();
            var amount = value[(branchIndex + branchCode.Length)..];

            // Canara IMPS special case:
            // 615318303553333,599.00
            // means:
            // Reference = 615318303553
            // Branch   = 33
            // Amount   = 3,599.00
            if (branchCode == "33"
                && value.Contains("IB-IMPS", StringComparison.OrdinalIgnoreCase)
                && amount.StartsWith("33,", StringComparison.Ordinal))
            {
                var correctedAmount = amount[1..];

                if (IsMoney(correctedAmount)
                    && ShouldUseCorrectedImpsAmount(value, amount, correctedAmount, balance, previousBalance))
                {
                    amount = correctedAmount;
                }
            }

            if (IsMoney(amount))
            {
                return new ExtractedAmountColumns(
                    Details: details,
                    BranchCode: branchCode,
                    TransactionAmount: amount);
            }

            LogExtractBranchAmountFailed(logger, value, details, branchCode, amount, balance);

            searchStart = branchIndex - 1;
        }

        return null;
    }

    private static bool ShouldUseCorrectedImpsAmount(
        string value,
        string originalAmount,
        string correctedAmount,
        string balance,
        decimal? previousBalance)
    {
        if (previousBalance is null)
        {
            return false;
        }

        var currentBalance = ParseAmount(balance);
        var original = ParseAmount(originalAmount);
        var corrected = ParseAmount(correctedAmount);
        var isDebit = IsDebit(value);
        var isCredit = IsCredit(value);

        if (!isDebit && !isCredit)
        {
            return false;
        }

        var originalReconciles = Reconciles(previousBalance.Value, currentBalance, original, isCredit);
        var correctedReconciles = Reconciles(previousBalance.Value, currentBalance, corrected, isCredit);

        return correctedReconciles && !originalReconciles;
    }

    private static bool Reconciles(decimal previousBalance, decimal currentBalance, decimal amount, bool isCredit)
    {
        var expectedBalance = isCredit
            ? previousBalance + amount
            : previousBalance - amount;

        return Math.Abs(expectedBalance - currentBalance) <= 0.01m;
    }

    private static void LogExtractBranchAmountFailed(
        ILogger? logger,
        string value,
        string narration,
        string branchCode,
        string amount,
        string balance)
    {
        logger?.LogWarning(
            """
            ExtractBranchAmount FAILED
            Value={Value}
            Narration={Narration}
            Branch={Branch}
            Amount={Amount}
            Balance={Balance}
            """,
            value,
            TransactionClassificationHelper.NormalizeNarration(narration),
            branchCode,
            amount,
            balance);
    }

    private static string? ExtractReferenceNumber(string details)
    {
        var impsMarkerIndex = details.IndexOf("IB-IMPS", StringComparison.OrdinalIgnoreCase);
        if (impsMarkerIndex > 0)
        {
            var impsReferenceMatch = Regex.Match(details[..impsMarkerIndex], @"\d{8,}$");
            if (impsReferenceMatch.Success)
            {
                return impsReferenceMatch.Value;
            }
        }

        if (details.Contains("IMPS", StringComparison.OrdinalIgnoreCase))
        {
            var impsReferenceMatch = Regex.Match(details, @"\d{8,}");
            if (impsReferenceMatch.Success)
            {
                return impsReferenceMatch.Value;
            }
        }

        var referenceMatch = Regex.Match(details, @"[A-Z0-9]{8,}", RegexOptions.IgnoreCase);
        return referenceMatch.Success ? referenceMatch.Value : null;
    }

    private static void LogSkippingNonTransactionRow(ILogger? logger, string row)
    {
        logger?.LogDebug(
            "Skipping non-transaction row: {Row}",
            row);
    }

    private static decimal ParseAmount(string value, string? row = null)
    {
        try
        {
            return decimal.Parse(
                value.Replace(",", string.Empty),
                NumberStyles.Number | NumberStyles.AllowLeadingSign,
                CultureInfo.InvariantCulture);
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException($"Failed to parse amount '{value}' from row: {row}", ex);
        }
    }

    private sealed record AmountColumns(decimal Balance, decimal TransactionAmount, string BranchCode, string Details);

    private sealed record ExtractedAmountColumns(string Details, string BranchCode, string TransactionAmount);
}
