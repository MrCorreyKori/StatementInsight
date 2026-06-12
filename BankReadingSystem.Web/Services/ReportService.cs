using BankReadingSystem.Web.Data;
using BankReadingSystem.Web.ViewModels;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using System.Globalization;

namespace BankReadingSystem.Web.Services;

public interface IReportService
{
    Task<List<SelectListItem>> GetVendorOptionsAsync(CancellationToken cancellationToken = default);

    Task<List<ReportRowViewModel>> GetDateRangeReportAsync(DateTime fromDate, DateTime toDate, int? vendorId, CancellationToken cancellationToken = default);

    Task<List<ReportRowViewModel>> GetMonthlyReportAsync(int month, int year, int? vendorId, CancellationToken cancellationToken = default);

    Task<List<ReportRowViewModel>> GetQuarterlyReportAsync(int quarter, int year, int? vendorId, CancellationToken cancellationToken = default);

    Task<List<VendorReportSummaryViewModel>> GetVendorWiseReportAsync(DateTime? fromDate, DateTime? toDate, CancellationToken cancellationToken = default);
}

public class ReportService : IReportService
{
    private readonly ApplicationDbContext _context;

    public ReportService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<List<SelectListItem>> GetVendorOptionsAsync(CancellationToken cancellationToken = default)
        => await _context.Vendors
            .AsNoTracking()
            .Where(v => v.IsActive)
            .OrderBy(v => v.VendorName)
            .Select(v => new SelectListItem(v.VendorName, v.VendorId.ToString(CultureInfo.InvariantCulture)))
            .ToListAsync(cancellationToken);

    public Task<List<ReportRowViewModel>> GetDateRangeReportAsync(DateTime fromDate, DateTime toDate, int? vendorId, CancellationToken cancellationToken = default)
        => BuildTransactionReportQuery(fromDate.Date, toDate.Date.AddDays(1), vendorId).ToListAsync(cancellationToken);

    public Task<List<ReportRowViewModel>> GetMonthlyReportAsync(int month, int year, int? vendorId, CancellationToken cancellationToken = default)
    {
        var fromDate = new DateTime(year, month, 1);
        return BuildTransactionReportQuery(fromDate, fromDate.AddMonths(1), vendorId).ToListAsync(cancellationToken);
    }

    public Task<List<ReportRowViewModel>> GetQuarterlyReportAsync(int quarter, int year, int? vendorId, CancellationToken cancellationToken = default)
    {
        var fromDate = new DateTime(year, ((quarter - 1) * 3) + 1, 1);
        return BuildTransactionReportQuery(fromDate, fromDate.AddMonths(3), vendorId).ToListAsync(cancellationToken);
    }

    public async Task<List<VendorReportSummaryViewModel>> GetVendorWiseReportAsync(DateTime? fromDate, DateTime? toDate, CancellationToken cancellationToken = default)
    {
        var query = _context.Transactions.AsNoTracking().Where(t => !t.IsCharge);

        if (fromDate.HasValue)
        {
            query = query.Where(t => t.TransactionDate >= fromDate.Value.Date);
        }

        if (toDate.HasValue)
        {
            query = query.Where(t => t.TransactionDate < toDate.Value.Date.AddDays(1));
        }

        return await query
            .GroupBy(t => t.Vendor != null ? t.Vendor.VendorName : (t.VendorDisplayName ?? "Unmapped"))
            .Select(g => new VendorReportSummaryViewModel
            {
                VendorName = g.Key,
                TransactionCount = g.Count(),
                TotalDebit = g.Sum(t => t.DebitAmount),
                TotalCredit = g.Sum(t => t.CreditAmount)
            })
            .OrderByDescending(x => x.TotalDebit)
            .ToListAsync(cancellationToken);
    }

    private IQueryable<ReportRowViewModel> BuildTransactionReportQuery(DateTime fromDate, DateTime toDateExclusive, int? vendorId)
    {
        var query = _context.Transactions
            .AsNoTracking()
            .Where(t => !t.IsCharge && t.TransactionDate >= fromDate && t.TransactionDate < toDateExclusive);

        if (vendorId.HasValue)
        {
            query = query.Where(t => t.VendorId == vendorId.Value);
        }

        return query
            .OrderByDescending(t => t.TransactionDate)
            .ThenByDescending(t => t.TransactionId)
            .Select(t => new ReportRowViewModel
            {
                TransactionDate = t.TransactionDate,
                VendorName = t.Vendor != null ? t.Vendor.VendorName : (t.VendorDisplayName ?? "Unmapped"),
                Mode = t.Mode,
                ReferenceNumber = t.ReferenceNumber,
                Narration = t.Narration,
                DebitAmount = t.DebitAmount,
                CreditAmount = t.CreditAmount,
                Balance = t.Balance
            });
    }
}
