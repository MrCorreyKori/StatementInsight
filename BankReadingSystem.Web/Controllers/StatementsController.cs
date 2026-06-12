using BankReadingSystem.Web.Data;
using BankReadingSystem.Web.Services;
using BankReadingSystem.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BankReadingSystem.Web.Controllers;

[Authorize]
public class StatementsController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly ITransactionImportService _importService;

    public StatementsController(ApplicationDbContext context, ITransactionImportService importService)
    {
        _context = context;
        _importService = importService;
    }

    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var uploads = await _context.StatementUploads
            .AsNoTracking()
            .OrderByDescending(s => s.UploadedDate)
            .Select(s => new StatementUploadListItemViewModel
            {
                StatementUploadId = s.StatementUploadId,
                FileName = s.FileName,
                StatementFromDate = s.StatementFromDate,
                StatementToDate = s.StatementToDate,
                UploadedDate = s.UploadedDate,
                UploadedBy = s.UploadedBy,
                ImportedTransactionCount = s.ImportedTransactionCount
            })
            .ToListAsync(cancellationToken);

        return View(uploads);
    }

    public IActionResult Upload()
        => View(new StatementUploadViewModel());

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(20_000_000)]
    public async Task<IActionResult> Upload(StatementUploadViewModel model, CancellationToken cancellationToken)
    {
        if (model.StatementPdf is null)
        {
            ModelState.AddModelError(nameof(model.StatementPdf), "Please select a CSV or PDF statement file.");
        }
        else
        {
            var extension = Path.GetExtension(model.StatementPdf.FileName);
            if (!extension.Equals(".csv", StringComparison.OrdinalIgnoreCase)
                && !extension.Equals(".pdf", StringComparison.OrdinalIgnoreCase))
            {
                ModelState.AddModelError(nameof(model.StatementPdf), "Only CSV and PDF statement files are allowed.");
            }
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        try
        {
            var uploadedBy = User.Identity?.Name ?? "Unknown";
            var result = await _importService.ImportAsync(model.StatementPdf!, uploadedBy, cancellationToken);
            return View("UploadResult", new StatementUploadResultViewModel
            {
                StatementUploadId = result.StatementUploadId,
                FileName = model.StatementPdf!.FileName,
                ParsedTransactionCount = result.ParsedTransactionCount,
                ImportedTransactionCount = result.ImportedTransactionCount,
                SkippedDuplicateCount = result.SkippedDuplicateCount,
                ChargeCount = result.ChargeCount,
                ValidationResult = result.ValidationResult
            });
        }
        catch (Exception ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return View(model);
        }
    }
}
