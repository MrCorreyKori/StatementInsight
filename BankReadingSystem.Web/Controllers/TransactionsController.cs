using BankReadingSystem.Web.Data;
using BankReadingSystem.Web.Security;
using BankReadingSystem.Web.Services;
using BankReadingSystem.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using System.Globalization;

namespace BankReadingSystem.Web.Controllers;

[Authorize]
public class TransactionsController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly IReportService _reportService;

    public TransactionsController(ApplicationDbContext context, IReportService reportService)
    {
        _context = context;
        _reportService = reportService;
    }

    public async Task<IActionResult> Search(SearchViewModel model, CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(model.Query))
        {
            model.Results = await BuildSearchQuery(model.Query, model.IncludeCharges)
                .Take(500)
                .ToListAsync(cancellationToken);
        }

        return View(model);
    }

    public async Task<IActionResult> LastN(LastNTransactionsViewModel model, CancellationToken cancellationToken)
    {
        model.Vendors = await _reportService.GetVendorOptionsAsync(cancellationToken);

        var query = _context.Transactions.AsNoTracking().Where(t => !t.IsCharge);
        if (model.VendorId.HasValue)
        {
            query = query.Where(t => t.VendorId == model.VendorId.Value);
        }

        query = model.TransactionType switch
        {
            "Debit" => query.Where(t => t.DebitAmount > 0),
            "Credit" => query.Where(t => t.CreditAmount > 0),
            _ => query
        };

        model.Results = await query
            .OrderByDescending(t => t.TransactionDate)
            .ThenByDescending(t => t.TransactionId)
            .Take(model.Count)
            .Select(t => new TransactionListItemViewModel
            {
                TransactionId = t.TransactionId,
                TransactionDate = t.TransactionDate,
                VendorId = t.VendorId,
                VendorName = t.Vendor != null ? t.Vendor.VendorName : (t.VendorDisplayName ?? "Unmapped"),
                VendorDisplayName = t.VendorDisplayName,
                Mode = t.Mode,
                ReferenceNumber = t.ReferenceNumber,
                Narration = t.Narration,
                DebitAmount = t.DebitAmount,
                CreditAmount = t.CreditAmount,
                Balance = t.Balance,
                IsCharge = t.IsCharge
            })
            .ToListAsync(cancellationToken);

        return View(model);
    }

    [Authorize(Roles = ApplicationRoles.Admin)]
    public async Task<IActionResult> EditVendor(long id, CancellationToken cancellationToken)
    {
        var transaction = await _context.Transactions
            .AsNoTracking()
            .Select(t => new
            {
                t.TransactionId,
                t.TransactionDate,
                t.VendorId,
                t.VendorDisplayName,
                t.Narration,
                t.DebitAmount,
                t.CreditAmount,
                VendorName = t.Vendor != null ? t.Vendor.VendorName : null
            })
            .FirstOrDefaultAsync(t => t.TransactionId == id, cancellationToken);

        if (transaction is null)
        {
            return NotFound();
        }

        var assignmentType = transaction.VendorId.HasValue
            ? "Existing"
            : string.IsNullOrWhiteSpace(transaction.VendorDisplayName)
                ? "None"
                : "Temporary";

        var vendors = await GetActiveVendorOptionsAsync(cancellationToken);

        return Json(new
        {
            transaction.TransactionId,
            transaction.TransactionDate,
            transaction.VendorId,
            transaction.VendorDisplayName,
            transaction.Narration,
            transaction.DebitAmount,
            transaction.CreditAmount,
            transaction.VendorName,
            AssignmentType = assignmentType,
            Vendors = vendors.Select(v => new { Id = v.Value, Text = v.Text })
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = ApplicationRoles.Admin)]
    public async Task<IActionResult> EditVendor(TransactionVendorEditViewModel model, CancellationToken cancellationToken)
    {
        var transaction = await _context.Transactions.FindAsync([model.TransactionId], cancellationToken);
        if (transaction is null)
        {
            return NotFound();
        }

        switch (model.AssignmentType)
        {
            case "Existing":
                if (!model.VendorId.HasValue
                    || !await _context.Vendors.AnyAsync(v => v.VendorId == model.VendorId.Value && v.IsActive, cancellationToken))
                {
                    ModelState.AddModelError(nameof(model.VendorId), "Select an active vendor.");
                }

                transaction.VendorId = model.VendorId;
                transaction.VendorDisplayName = null;
                break;

            case "Temporary":
                if (string.IsNullOrWhiteSpace(model.VendorDisplayName))
                {
                    ModelState.AddModelError(nameof(model.VendorDisplayName), "Enter a temporary vendor name.");
                }

                transaction.VendorId = null;
                transaction.VendorDisplayName = model.VendorDisplayName?.Trim();
                break;

            case "None":
                transaction.VendorId = null;
                transaction.VendorDisplayName = null;
                break;

            default:
                ModelState.AddModelError(nameof(model.AssignmentType), "Select a valid vendor assignment.");
                break;
        }

        if (ModelState.IsValid)
        {
            await _context.SaveChangesAsync(cancellationToken);
            TempData["StatusMessage"] = "Transaction vendor assignment updated.";
        }
        else
        {
            TempData["StatusMessage"] = string.Join(" ", ModelState.Values
                .SelectMany(v => v.Errors)
                .Select(e => e.ErrorMessage));
        }

        return RedirectToLocal(model.ReturnUrl);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = ApplicationRoles.Admin)]
    public async Task<IActionResult> ToggleCharge(long id, string? returnUrl, CancellationToken cancellationToken)
    {
        var transaction = await _context.Transactions.FindAsync([id], cancellationToken);
        if (transaction is null)
        {
            return NotFound();
        }

        transaction.IsCharge = !transaction.IsCharge;
        await _context.SaveChangesAsync(cancellationToken);

        TempData["StatusMessage"] = transaction.IsCharge
            ? "Transaction marked as charge."
            : "Transaction charge mark removed.";

        return RedirectToLocal(returnUrl);
    }

    private IQueryable<TransactionListItemViewModel> BuildSearchQuery(string queryText, bool includeCharges)
    {
        var normalized = queryText.Trim();
        var query = _context.Transactions.AsNoTracking().AsQueryable();

        if (!includeCharges)
        {
            query = query.Where(t => !t.IsCharge);
        }

        if (decimal.TryParse(normalized, NumberStyles.Number, CultureInfo.InvariantCulture, out var amount))
        {
            query = query.Where(t => t.DebitAmount == amount || t.CreditAmount == amount);
        }
        else
        {
            query = query.Where(t =>
                t.Narration.Contains(normalized)
                || t.ReferenceNumber.Contains(normalized)
                || (t.Vendor != null && t.Vendor.VendorName.Contains(normalized))
                || (t.VendorDisplayName != null && t.VendorDisplayName.Contains(normalized)));
        }

        return query
            .OrderByDescending(t => t.TransactionDate)
            .ThenByDescending(t => t.TransactionId)
            .Select(t => new TransactionListItemViewModel
            {
                TransactionId = t.TransactionId,
                TransactionDate = t.TransactionDate,
                VendorId = t.VendorId,
                VendorName = t.Vendor != null ? t.Vendor.VendorName : (t.VendorDisplayName ?? "Unmapped"),
                VendorDisplayName = t.VendorDisplayName,
                Mode = t.Mode,
                ReferenceNumber = t.ReferenceNumber,
                Narration = t.Narration,
                DebitAmount = t.DebitAmount,
                CreditAmount = t.CreditAmount,
                Balance = t.Balance,
                IsCharge = t.IsCharge
            });
    }

    private Task<List<SelectListItem>> GetActiveVendorOptionsAsync(CancellationToken cancellationToken)
        => _context.Vendors
            .AsNoTracking()
            .Where(v => v.IsActive)
            .OrderBy(v => v.VendorName)
            .Select(v => new SelectListItem(v.VendorName, v.VendorId.ToString(CultureInfo.InvariantCulture)))
            .ToListAsync(cancellationToken);

    private IActionResult RedirectToLocal(string? returnUrl)
        => !string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl)
            ? LocalRedirect(returnUrl)
            : RedirectToAction(nameof(Search));
}
