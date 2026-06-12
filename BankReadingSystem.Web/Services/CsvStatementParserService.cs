using System.Globalization;
using BankReadingSystem.Web.Helpers;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.VisualBasic.FileIO;

namespace BankReadingSystem.Web.Services;

public interface ICsvStatementParserService
{
    Task<ParsedStatement> ParseAsync(IFormFile file, CancellationToken cancellationToken = default);
}

public class CsvStatementParserService : ICsvStatementParserService
{
    private const string TransactionDateFormat = "dd-MM-yyyy HH:mm:ss";
    private const string ValueDateFormat = "dd MMM yyyy";
    private readonly ILogger<CsvStatementParserService> _logger;

    public CsvStatementParserService(ILogger<CsvStatementParserService> logger)
    {
        _logger = logger;
    }

    public async Task<ParsedStatement> ParseAsync(IFormFile file, CancellationToken cancellationToken = default)
    {
        using var reader = new StreamReader(file.OpenReadStream());
        var csv = await reader.ReadToEndAsync(cancellationToken);
        var transactions = ParseTransactions(csv);

        if (transactions.Count == 0)
        {
            throw new InvalidOperationException("No transactions were found in the CSV statement. Please verify this is a Canara Bank CSV statement.");
        }

        return new ParsedStatement
        {
            StatementFromDate = transactions.Min(t => t.TransactionDate),
            StatementToDate = transactions.Max(t => t.TransactionDate),
            Transactions = transactions
        };
    }

    internal List<ParsedTransaction> ParseTransactions(string csv)
    {
        using var textReader = new StringReader(NormalizeExcelFormulaFields(csv));
        using var parser = new TextFieldParser(textReader)
        {
            TextFieldType = FieldType.Delimited,
            HasFieldsEnclosedInQuotes = true,
            TrimWhiteSpace = false
        };
        parser.SetDelimiters(",");

        string[]? header = null;
        while (!parser.EndOfData)
        {
            var fields = parser.ReadFields();
            if (fields is null || fields.Length == 0)
            {
                continue;
            }

            if (fields.Any(field => CleanCsvValue(field).Equals("Txn Date", StringComparison.OrdinalIgnoreCase)))
            {
                header = fields.Select(CleanCsvValue).ToArray();
                break;
            }
        }

        if (header is null)
        {
            throw new InvalidOperationException("CSV transaction header row was not found. Expected a row containing 'Txn Date'.");
        }

        var columns = BuildColumnMap(header);
        var transactions = new List<ParsedTransaction>();
        decimal? previousBalance = null;

        while (!parser.EndOfData)
        {
            var fields = parser.ReadFields();
            if (fields is null || fields.All(string.IsNullOrWhiteSpace))
            {
                continue;
            }

            var transaction = ParseTransaction(fields, columns, previousBalance);
            if (transaction is null)
            {
                continue;
            }

            transactions.Add(transaction);
            previousBalance = transaction.Balance;
        }

        _logger.LogInformation("CSV transaction parse summary: Parsed={Parsed}", transactions.Count);
        return transactions;
    }

    private static Dictionary<string, int> BuildColumnMap(string[] header)
    {
        var columns = header
            .Select((name, index) => new { Name = name.Trim(), Index = index })
            .Where(column => !string.IsNullOrWhiteSpace(column.Name))
            .GroupBy(column => column.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.First().Index, StringComparer.OrdinalIgnoreCase);

        var requiredColumns = new[]
        {
            "Txn Date",
            "Value Date",
            "Cheque No.",
            "Description",
            "Debit",
            "Credit",
            "Balance"
        };

        var missingColumns = requiredColumns
            .Where(column => !columns.ContainsKey(column))
            .ToArray();

        if (missingColumns.Length > 0)
        {
            throw new InvalidOperationException($"CSV transaction header is missing required column(s): {string.Join(", ", missingColumns)}.");
        }

        return columns;
    }

    private static ParsedTransaction? ParseTransaction(string[] fields, IReadOnlyDictionary<string, int> columns, decimal? previousBalance)
    {
        var transactionDateText = GetField(fields, columns, "Txn Date");
        if (string.IsNullOrWhiteSpace(transactionDateText))
        {
            return null;
        }

        var valueDateText = GetField(fields, columns, "Value Date");
        var referenceNumber = GetField(fields, columns, "Cheque No.");
        var narration = TransactionClassificationHelper.NormalizeNarration(GetField(fields, columns, "Description"));
        var debit = ParseAmount(GetField(fields, columns, "Debit"));
        var credit = ParseAmount(GetField(fields, columns, "Credit"));
        var balance = ParseAmount(GetField(fields, columns, "Balance"));

        if (debit == 0m && credit == 0m && string.IsNullOrWhiteSpace(narration))
        {
            return null;
        }

        if (!DateTime.TryParseExact(transactionDateText, TransactionDateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var transactionDate))
        {
            throw new InvalidOperationException($"Failed to parse CSV transaction date '{transactionDateText}'. Expected format '{TransactionDateFormat}'.");
        }

        if (!DateTime.TryParseExact(valueDateText, ValueDateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var valueDate))
        {
            throw new InvalidOperationException($"Failed to parse CSV value date '{valueDateText}'. Expected format '{ValueDateFormat}'.");
        }

        if (previousBalance is not null)
        {
            var expectedBalance = previousBalance.Value - debit + credit;
            if (expectedBalance != balance)
            {
                throw new InvalidOperationException($"CSV balance continuity failed for transaction '{narration}' on {transactionDate:dd-MM-yyyy HH:mm:ss}. Expected {expectedBalance:N2}, found {balance:N2}.");
            }
        }

        var tokens = narration.Split(' ', StringSplitOptions.RemoveEmptyEntries);

        return new ParsedTransaction
        {
            TransactionDate = transactionDate,
            ValueDate = valueDate,
            ReferenceNumber = string.IsNullOrWhiteSpace(referenceNumber)
                ? TransactionClassificationHelper.BuildFallbackReference(transactionDate, narration, debit, credit)
                : referenceNumber,
            Narration = narration,
            Mode = TransactionClassificationHelper.IsBankCharge(narration)
                ? "Bank Charge"
                : TransactionClassificationHelper.GetMode(tokens),
            DebitAmount = debit,
            CreditAmount = credit,
            Balance = balance,
            IsCharge = TransactionClassificationHelper.IsBankCharge(narration)
        };
    }

    private static string GetField(string[] fields, IReadOnlyDictionary<string, int> columns, string columnName)
    {
        var index = columns[columnName];
        return index < fields.Length ? CleanCsvValue(fields[index]) : string.Empty;
    }

    internal static string CleanCsvValue(string? value)
    {
        var cleaned = (value ?? string.Empty).Trim();
        if (cleaned.Length >= 3 && cleaned.StartsWith("=\"", StringComparison.Ordinal) && cleaned.EndsWith('"'))
        {
            cleaned = cleaned[2..^1];
        }

        return cleaned.Trim();
    }

    private static string NormalizeExcelFormulaFields(string csv)
        => csv.Replace("=\"", "\"", StringComparison.Ordinal);

    private static decimal ParseAmount(string value)
    {
        var cleaned = CleanCsvValue(value);
        if (string.IsNullOrWhiteSpace(cleaned))
        {
            return 0m;
        }

        return decimal.Parse(
            cleaned.Replace(",", string.Empty),
            NumberStyles.Number | NumberStyles.AllowLeadingSign,
            CultureInfo.InvariantCulture);
    }
}
