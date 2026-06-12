namespace BankReadingSystem.Web.Services;

public class ParsedStatement
{
    public DateTime StatementFromDate { get; set; }

    public DateTime StatementToDate { get; set; }

    public List<ParsedTransaction> Transactions { get; set; } = new();
}

public class ParsedTransaction
{
    public DateTime TransactionDate { get; set; }

    public DateTime ValueDate { get; set; }

    public string ReferenceNumber { get; set; } = string.Empty;

    public string Narration { get; set; } = string.Empty;

    public string Mode { get; set; } = string.Empty;

    public decimal DebitAmount { get; set; }

    public decimal CreditAmount { get; set; }

    public decimal Balance { get; set; }

    public bool IsCharge { get; set; }
}

public class TransactionImportResult
{
    public int StatementUploadId { get; set; }

    public int ParsedTransactionCount { get; set; }

    public int ImportedTransactionCount { get; set; }

    public int SkippedDuplicateCount { get; set; }

    public int ChargeCount { get; set; }

    public ImportValidationResult ValidationResult { get; set; } = new();
}

public class ImportValidationResult
{
    public bool Passed { get; set; }

    public int TransactionCount { get; set; }

    public decimal TotalDebits { get; set; }

    public decimal TotalCredits { get; set; }

    public decimal OpeningBalance { get; set; }

    public decimal ClosingBalance { get; set; }

    public bool RunningBalanceValid { get; set; }

    public int RunningBalanceFailureCount { get; set; }

    public List<string> RunningBalanceErrors { get; set; } = new();

    public bool GoldenDatasetCompared { get; set; }

    public bool GoldenDatasetMatched { get; set; }

    public string? GoldenDatasetName { get; set; }

    public List<string> GoldenDatasetDifferences { get; set; } = new();
}
