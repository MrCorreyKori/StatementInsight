using BankReadingSystem.Web.Data;
using BankReadingSystem.Web.Models;
using BankReadingSystem.Web.Security;
using BankReadingSystem.Web.Services;
using BankReadingSystem.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BankReadingSystem.Web.Controllers;

[Authorize]
public class VendorsController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly IVendorMatchingService _vendorMatchingService;

    public VendorsController(ApplicationDbContext context, IVendorMatchingService vendorMatchingService)
    {
        _context = context;
        _vendorMatchingService = vendorMatchingService;
    }

    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var vendors = await _context.Vendors
            .AsNoTracking()
            .OrderBy(v => v.VendorName)
            .Select(v => new VendorListItemViewModel
            {
                VendorId = v.VendorId,
                VendorName = v.VendorName,
                AccountNumber = v.AccountNumber,
                IFSCCode = v.IFSCCode,
                AccountLast4Digits = v.AccountLast4Digits,
                IsActive = v.IsActive,
                TransactionCount = v.Transactions.Count
            })
            .ToListAsync(cancellationToken);

        return View(vendors);
    }

    public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
    {
        var vendor = await _context.Vendors
            .AsNoTracking()
            .Include(v => v.Transactions.OrderByDescending(t => t.TransactionDate).Take(20))
            .FirstOrDefaultAsync(v => v.VendorId == id, cancellationToken);

        return vendor is null ? NotFound() : View(vendor);
    }

    [Authorize(Roles = ApplicationRoles.Admin)]
    public IActionResult Create()
        => View(new VendorFormViewModel());

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = ApplicationRoles.Admin)]
    public async Task<IActionResult> Create(VendorFormViewModel model, CancellationToken cancellationToken)
    {
        await ValidateUniqueAccountNumberAsync(model, cancellationToken);
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        _context.Vendors.Add(new Vendor
        {
            VendorName = model.VendorName.Trim(),
            AccountNumber = model.AccountNumber.Trim(),
            IFSCCode = model.IFSCCode?.Trim().ToUpperInvariant(),
            AccountLast4Digits = model.AccountLast4Digits.Trim(),
            IsActive = model.IsActive,
            CreatedDate = DateTime.UtcNow
        });

        await _context.SaveChangesAsync(cancellationToken);
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = ApplicationRoles.Admin)]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
    {
        var vendor = await _context.Vendors.FindAsync([id], cancellationToken);
        if (vendor is null)
        {
            return NotFound();
        }

        return View(new VendorFormViewModel
        {
            VendorId = vendor.VendorId,
            VendorName = vendor.VendorName,
            AccountNumber = vendor.AccountNumber,
            IFSCCode = vendor.IFSCCode,
            AccountLast4Digits = vendor.AccountLast4Digits,
            IsActive = vendor.IsActive
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = ApplicationRoles.Admin)]
    public async Task<IActionResult> Edit(int id, VendorFormViewModel model, CancellationToken cancellationToken)
    {
        if (id != model.VendorId)
        {
            return BadRequest();
        }

        await ValidateUniqueAccountNumberAsync(model, cancellationToken);
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var vendor = await _context.Vendors.FindAsync([id], cancellationToken);
        if (vendor is null)
        {
            return NotFound();
        }

        vendor.VendorName = model.VendorName.Trim();
        vendor.AccountNumber = model.AccountNumber.Trim();
        vendor.IFSCCode = model.IFSCCode?.Trim().ToUpperInvariant();
        vendor.AccountLast4Digits = model.AccountLast4Digits.Trim();
        vendor.IsActive = model.IsActive;

        await _context.SaveChangesAsync(cancellationToken);
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = ApplicationRoles.Admin)]
    public async Task<IActionResult> Disable(int id, CancellationToken cancellationToken)
    {
        var vendor = await _context.Vendors.FindAsync([id], cancellationToken);
        if (vendor is null)
        {
            return NotFound();
        }

        vendor.IsActive = false;
        await _context.SaveChangesAsync(cancellationToken);
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = ApplicationRoles.Admin)]
    public async Task<IActionResult> ReprocessUnmappedTransactions(CancellationToken cancellationToken)
    {
        var unmappedTransactions = await _context.Transactions
            .Where(t => t.VendorId == null && t.VendorDisplayName == null)
            .OrderBy(t => t.TransactionDate)
            .ThenBy(t => t.TransactionId)
            .ToListAsync(cancellationToken);

        var updated = 0;
        foreach (var transaction in unmappedTransactions)
        {
            var vendorId = await _vendorMatchingService.MatchVendorIdAsync(transaction.Narration, cancellationToken);
            if (vendorId.HasValue)
            {
                transaction.VendorId = vendorId;
                updated++;
            }
        }

        await _context.SaveChangesAsync(cancellationToken);

        var remainingUnmapped = await _context.Transactions
            .CountAsync(t => t.VendorId == null && t.VendorDisplayName == null, cancellationToken);

        TempData["RemapTransactionsScanned"] = unmappedTransactions.Count;
        TempData["RemapTransactionsUpdated"] = updated;
        TempData["RemapTransactionsRemainingUnmapped"] = remainingUnmapped;

        return RedirectToAction(nameof(Index));
    }

    private async Task ValidateUniqueAccountNumberAsync(VendorFormViewModel model, CancellationToken cancellationToken)
    {
        var accountNumber = model.AccountNumber.Trim();
        var exists = await _context.Vendors.AnyAsync(v =>
            v.AccountNumber == accountNumber && v.VendorId != model.VendorId,
            cancellationToken);

        if (exists)
        {
            ModelState.AddModelError(nameof(model.AccountNumber), "A vendor with this account number already exists.");
        }
    }
}
