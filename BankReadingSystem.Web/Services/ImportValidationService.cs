using System.Text.Json;
using Microsoft.AspNetCore.Hosting;

namespace BankReadingSystem.Web.Services;

public interface IImportValidationService
{
    Task<ImportValidationResult> ValidateAsync(
        ParsedStatement parsedStatement,
        string originalFileName,
        CancellationToken cancellationToken = default);
}

public class ImportValidationService : IImportValidationService
{
    private const decimal BalanceTolerance = 0.01m;
    private readonly IWebHostEnvironment _environment;

    public ImportValidationService(IWebHostEnvironment environment)
    {
        _environment = environment;
    }

    public async Task<ImportValidationResult> ValidateAsync(
        ParsedStatement parsedStatement,
        string originalFileName,
        CancellationToken cancellationToken = default)
    {
        var result = BuildSummary(parsedStatement);

        ValidateRunningBalances(parsedStatement, result);
        await CompareGoldenDatasetAsync(result, originalFileName, cancellationToken);

        result.Passed = result.RunningBalanceValid
                        && (!result.GoldenDatasetCompared || result.GoldenDatasetMatched);

        return result;
    }

    private static ImportValidationResult BuildSummary(ParsedStatement parsedStatement)
    {
        var transactions = parsedStatement.Transactions;
        var result = new ImportValidationResult
        {
            TransactionCount = transactions.Count,
            TotalDebits = transactions.Sum(t => t.DebitAmount),
            TotalCredits = transactions.Sum(t => t.CreditAmount),
            RunningBalanceValid = true
        };

        if (transactions.Count == 0)
        {
            return result;
        }

        var firstTransaction = transactions[0];
        var lastTransaction = transactions[^1];

        result.OpeningBalance = firstTransaction.Balance
                                + firstTransaction.DebitAmount
                                - firstTransaction.CreditAmount;
        result.ClosingBalance = lastTransaction.Balance;

        return result;
    }

    private static void ValidateRunningBalances(
        ParsedStatement parsedStatement,
        ImportValidationResult result)
    {
        var transactions = parsedStatement.Transactions;

        for (var index = 1; index < transactions.Count; index++)
        {
            var previousTransaction = transactions[index - 1];
            var currentTransaction = transactions[index];
            var expectedBalance = previousTransaction.Balance
                                  - currentTransaction.DebitAmount
                                  + currentTransaction.CreditAmount;

            if (BalancesMatch(expectedBalance, currentTransaction.Balance))
            {
                continue;
            }

            result.RunningBalanceFailureCount++;
            result.RunningBalanceErrors.Add(
                $"Row {index + 1}: expected balance {expectedBalance:N2}, found {currentTransaction.Balance:N2} for {currentTransaction.TransactionDate:dd-MMM-yyyy HH:mm:ss}.");
        }

        result.RunningBalanceValid = result.RunningBalanceFailureCount == 0;
    }

    private async Task CompareGoldenDatasetAsync(
        ImportValidationResult result,
        string originalFileName,
        CancellationToken cancellationToken)
    {
        var goldenDatasets = await LoadGoldenDatasetsAsync(cancellationToken);
        var sourceFileName = Path.GetFileName(originalFileName);
        var goldenDataset = goldenDatasets.FirstOrDefault(dataset =>
            dataset.FileName.Equals(sourceFileName, StringComparison.OrdinalIgnoreCase));

        if (goldenDataset is null)
        {
            result.GoldenDatasetCompared = false;
            result.GoldenDatasetMatched = false;
            return;
        }

        result.GoldenDatasetCompared = true;
        result.GoldenDatasetName = goldenDataset.FileName;

        AddDifferenceIfMismatch(
            result,
            "Transaction count",
            goldenDataset.TransactionCount,
            result.TransactionCount);

        AddDifferenceIfMismatch(
            result,
            "Total debits",
            goldenDataset.TotalDebits,
            result.TotalDebits);

        AddDifferenceIfMismatch(
            result,
            "Total credits",
            goldenDataset.TotalCredits,
            result.TotalCredits);

        AddDifferenceIfMismatch(
            result,
            "Closing balance",
            goldenDataset.ClosingBalance,
            result.ClosingBalance);

        result.GoldenDatasetMatched = result.GoldenDatasetDifferences.Count == 0;
    }

    private async Task<List<GoldenDatasetExpectation>> LoadGoldenDatasetsAsync(CancellationToken cancellationToken)
    {
        var filePath = Path.Combine(
            _environment.ContentRootPath,
            "Data",
            "ImportValidationGoldenDatasets",
            "import-validation-golden-datasets.json");

        if (!File.Exists(filePath))
        {
            return new List<GoldenDatasetExpectation>();
        }

        await using var stream = File.OpenRead(filePath);
        return await JsonSerializer.DeserializeAsync<List<GoldenDatasetExpectation>>(
                   stream,
                   new JsonSerializerOptions
                   {
                       PropertyNameCaseInsensitive = true
                   },
                   cancellationToken)
               ?? new List<GoldenDatasetExpectation>();
    }

    private static void AddDifferenceIfMismatch(
        ImportValidationResult result,
        string label,
        int expected,
        int actual)
    {
        if (expected == actual)
        {
            return;
        }

        result.GoldenDatasetDifferences.Add($"{label}: expected {expected}, found {actual}.");
    }

    private static void AddDifferenceIfMismatch(
        ImportValidationResult result,
        string label,
        decimal expected,
        decimal actual)
    {
        if (BalancesMatch(expected, actual))
        {
            return;
        }

        result.GoldenDatasetDifferences.Add($"{label}: expected {expected:N2}, found {actual:N2}.");
    }

    private static bool BalancesMatch(decimal expected, decimal actual)
        => Math.Abs(expected - actual) <= BalanceTolerance;

    private sealed class GoldenDatasetExpectation
    {
        public string FileName { get; set; } = string.Empty;

        public int TransactionCount { get; set; }

        public decimal TotalDebits { get; set; }

        public decimal TotalCredits { get; set; }

        public decimal ClosingBalance { get; set; }
    }
}
