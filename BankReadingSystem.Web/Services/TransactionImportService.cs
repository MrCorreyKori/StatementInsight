using BankReadingSystem.Web.Data;
using BankReadingSystem.Web.Helpers;
using BankReadingSystem.Web.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace BankReadingSystem.Web.Services;

public interface ITransactionImportService
{
    Task<TransactionImportResult> ImportAsync(IFormFile file, string uploadedBy, CancellationToken cancellationToken = default);
}

public class TransactionImportService : ITransactionImportService
{
    private readonly ApplicationDbContext _context;
    private readonly IStatementParserService _pdfParser;
    private readonly ICsvStatementParserService _csvParser;
    private readonly IImportValidationService _importValidationService;
    private readonly IVendorMatchingService _vendorMatchingService;

    public TransactionImportService(
        ApplicationDbContext context,
        IStatementParserService pdfParser,
        ICsvStatementParserService csvParser,
        IImportValidationService importValidationService,
        IVendorMatchingService vendorMatchingService)
    {
        _context = context;
        _pdfParser = pdfParser;
        _csvParser = csvParser;
        _importValidationService = importValidationService;
        _vendorMatchingService = vendorMatchingService;
    }

    public async Task<TransactionImportResult> ImportAsync(IFormFile file, string uploadedBy, CancellationToken cancellationToken = default)
    {
        var extension = Path.GetExtension(file.FileName);
        var parsed = extension.Equals(".csv", StringComparison.OrdinalIgnoreCase)
            ? await _csvParser.ParseAsync(file, cancellationToken)
            : extension.Equals(".pdf", StringComparison.OrdinalIgnoreCase)
                ? await _pdfParser.ParseAsync(file, cancellationToken)
                : throw new InvalidOperationException("Only CSV and PDF statement files are allowed.");
        var validationResult = await _importValidationService.ValidateAsync(
            parsed,
            file.FileName,
            cancellationToken);

        var upload = new StatementUpload
        {
            FileName = Path.GetFileName(file.FileName),
            StatementFromDate = parsed.StatementFromDate,
            StatementToDate = parsed.StatementToDate,
            UploadedBy = uploadedBy,
            UploadedDate = DateTime.UtcNow
        };

        _context.StatementUploads.Add(upload);
        await _context.SaveChangesAsync(cancellationToken);

        var imported = 0;
        var skipped = 0;
        var chargeCount = 0;

        foreach (var parsedTransaction in parsed.Transactions)
        {
            var duplicateExists = await _context.Transactions.AnyAsync(t =>
                t.TransactionDate == parsedTransaction.TransactionDate
                && t.ReferenceNumber == parsedTransaction.ReferenceNumber
                && t.DebitAmount == parsedTransaction.DebitAmount
                && t.CreditAmount == parsedTransaction.CreditAmount
                && t.Narration == parsedTransaction.Narration,
                cancellationToken);

            if (duplicateExists)
            {
                skipped++;
                continue;
            }

            var isCharge = parsedTransaction.IsCharge || TransactionClassificationHelper.IsBankCharge(parsedTransaction.Narration);
            if (isCharge)
            {
                chargeCount++;
            }

            var transaction = new Transaction
            {
                StatementUploadId = upload.StatementUploadId,
                TransactionDate = parsedTransaction.TransactionDate,
                ValueDate = parsedTransaction.ValueDate,
                ReferenceNumber = parsedTransaction.ReferenceNumber,
                Narration = parsedTransaction.Narration,
                Mode = parsedTransaction.Mode,
                DebitAmount = parsedTransaction.DebitAmount,
                CreditAmount = parsedTransaction.CreditAmount,
                Balance = parsedTransaction.Balance,
                VendorId = await _vendorMatchingService.MatchVendorIdAsync(parsedTransaction.Narration, cancellationToken),
                IsCharge = isCharge,
                CreatedDate = DateTime.UtcNow
            };

            _context.Transactions.Add(transaction);
            imported++;
        }

        upload.ImportedTransactionCount = imported;
        await _context.SaveChangesAsync(cancellationToken);

        return new TransactionImportResult
        {
            StatementUploadId = upload.StatementUploadId,
            ParsedTransactionCount = parsed.Transactions.Count,
            ImportedTransactionCount = imported,
            SkippedDuplicateCount = skipped,
            ChargeCount = chargeCount,
            ValidationResult = validationResult
        };
    }

}
