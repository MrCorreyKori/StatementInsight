using BankReadingSystem.Web.Data;
using BankReadingSystem.Web.ViewModels;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using System.Globalization;

namespace BankReadingSystem.Web.Services;

public interface IDashboardService
{
    Task<DashboardViewModel> GetDashboardAsync(int month, int year, CancellationToken cancellationToken = default);
}

public class DashboardService : IDashboardService
{
    private readonly ApplicationDbContext _context;

    public DashboardService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<DashboardViewModel> GetDashboardAsync(int month, int year, CancellationToken cancellationToken = default)
    {
        var today = DateTime.Today;
        var monthStart = new DateTime(year, month, 1);
        var monthEnd = monthStart.AddMonths(1);

        var selectedTransactions = _context.Transactions.AsNoTracking()
            .Where(t => t.TransactionDate >= monthStart && t.TransactionDate < monthEnd);
        var selectedNonChargeTransactions = selectedTransactions.Where(t => !t.IsCharge);
        var selectedCharges = selectedTransactions.Where(t => t.IsCharge);
        var nonChargeTransactions = _context.Transactions.AsNoTracking().Where(t => !t.IsCharge);

        var lastTransactions = await selectedNonChargeTransactions
            .OrderByDescending(t => t.TransactionDate)
            .ThenByDescending(t => t.TransactionId)
            .Take(10)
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

        var dailySeries = await selectedNonChargeTransactions
            .GroupBy(t => t.TransactionDate.Date)
            .Select(g => new
            {
                Date = g.Key,
                Debit = g.Sum(t => t.DebitAmount),
                Credit = g.Sum(t => t.CreditAmount)
            })
            .OrderBy(x => x.Date)
            .ToListAsync(cancellationToken);

        var topVendors = await selectedNonChargeTransactions
            .GroupBy(t => t.Vendor != null ? t.Vendor.VendorName : (t.VendorDisplayName ?? "Unmapped"))
            .Select(g => new DashboardVendorSummaryViewModel
            {
                VendorName = g.Key,
                TransactionCount = g.Count(),
                TotalDebit = g.Sum(t => t.DebitAmount),
                TotalCredit = g.Sum(t => t.CreditAmount)
            })
            .OrderByDescending(v => v.TotalDebit)
            .ThenByDescending(v => v.TransactionCount)
            .Take(5)
            .ToListAsync(cancellationToken);

        var transactionYears = await _context.Transactions
            .AsNoTracking()
            .Select(t => t.TransactionDate.Year)
            .Distinct()
            .OrderByDescending(y => y)
            .ToListAsync(cancellationToken);
        if (!transactionYears.Contains(today.Year))
        {
            transactionYears.Insert(0, today.Year);
        }

        return new DashboardViewModel
        {
            SelectedMonth = month,
            SelectedYear = year,
            MonthOptions = Enumerable.Range(1, 12)
                .Select(m => new SelectListItem(
                    CultureInfo.CurrentCulture.DateTimeFormat.GetMonthName(m),
                    m.ToString(CultureInfo.InvariantCulture),
                    m == month))
                .ToList(),
            YearOptions = transactionYears
                .Select(y => new SelectListItem(
                    y.ToString(CultureInfo.InvariantCulture),
                    y.ToString(CultureInfo.InvariantCulture),
                    y == year))
                .ToList(),
            PaymentsMadeToday = await nonChargeTransactions
                .Where(t => t.TransactionDate.Date == today)
                .SumAsync(t => t.DebitAmount, cancellationToken),
            MonthlyDebitTotal = await selectedNonChargeTransactions.SumAsync(t => t.DebitAmount, cancellationToken),
            MonthlyCreditTotal = await selectedNonChargeTransactions.SumAsync(t => t.CreditAmount, cancellationToken),
            TransactionCount = await selectedTransactions.CountAsync(cancellationToken),
            ChargesTotal = await selectedCharges.SumAsync(t => t.DebitAmount, cancellationToken),
            ChargeCount = await selectedCharges.CountAsync(cancellationToken),
            TopVendors = topVendors,
            LastTransactions = lastTransactions,
            ChartLabels = dailySeries.Select(x => x.Date.ToString("dd MMM")).ToList(),
            DebitSeries = dailySeries.Select(x => x.Debit).ToList(),
            CreditSeries = dailySeries.Select(x => x.Credit).ToList()
        };
    }
}
