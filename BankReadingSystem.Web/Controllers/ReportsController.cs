using BankReadingSystem.Web.Services;
using BankReadingSystem.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BankReadingSystem.Web.Controllers;

[Authorize]
public class ReportsController : Controller
{
    private readonly ICsvExportService _csvExportService;
    private readonly IReportService _reportService;

    public ReportsController(IReportService reportService, ICsvExportService csvExportService)
    {
        _reportService = reportService;
        _csvExportService = csvExportService;
    }

    public async Task<IActionResult> VendorWise(DateTime? fromDate, DateTime? toDate, CancellationToken cancellationToken)
    {
        var rows = await _reportService.GetVendorWiseReportAsync(fromDate, toDate, cancellationToken);
        ViewBag.FromDate = fromDate?.ToString("yyyy-MM-dd");
        ViewBag.ToDate = toDate?.ToString("yyyy-MM-dd");
        return View(rows);
    }

    public async Task<IActionResult> ExportVendorWise(DateTime? fromDate, DateTime? toDate, CancellationToken cancellationToken)
    {
        var rows = await _reportService.GetVendorWiseReportAsync(fromDate, toDate, cancellationToken);
        return File(_csvExportService.ExportVendorSummaries(rows), "text/csv", "vendor-wise-report.csv");
    }

    public async Task<IActionResult> Monthly(ReportFilterViewModel model, CancellationToken cancellationToken)
    {
        model.Month ??= DateTime.Today.Month;
        model.Year ??= DateTime.Today.Year;
        model.Vendors = await _reportService.GetVendorOptionsAsync(cancellationToken);
        model.Rows = await _reportService.GetMonthlyReportAsync(model.Month.Value, model.Year.Value, model.VendorId, cancellationToken);
        return View(model);
    }

    public async Task<IActionResult> ExportMonthly(int month, int year, int? vendorId, CancellationToken cancellationToken)
    {
        var rows = await _reportService.GetMonthlyReportAsync(month, year, vendorId, cancellationToken);
        return File(_csvExportService.ExportReportRows(rows), "text/csv", "monthly-report.csv");
    }

    public async Task<IActionResult> Quarterly(ReportFilterViewModel model, CancellationToken cancellationToken)
    {
        model.Quarter ??= ((DateTime.Today.Month - 1) / 3) + 1;
        model.Year ??= DateTime.Today.Year;
        model.Vendors = await _reportService.GetVendorOptionsAsync(cancellationToken);
        model.Rows = await _reportService.GetQuarterlyReportAsync(model.Quarter.Value, model.Year.Value, model.VendorId, cancellationToken);
        return View(model);
    }

    public async Task<IActionResult> ExportQuarterly(int quarter, int year, int? vendorId, CancellationToken cancellationToken)
    {
        var rows = await _reportService.GetQuarterlyReportAsync(quarter, year, vendorId, cancellationToken);
        return File(_csvExportService.ExportReportRows(rows), "text/csv", "quarterly-report.csv");
    }

    public async Task<IActionResult> DateRange(ReportFilterViewModel model, CancellationToken cancellationToken)
    {
        model.FromDate ??= DateTime.Today.AddDays(-30);
        model.ToDate ??= DateTime.Today;
        model.Vendors = await _reportService.GetVendorOptionsAsync(cancellationToken);
        model.Rows = await _reportService.GetDateRangeReportAsync(model.FromDate.Value, model.ToDate.Value, model.VendorId, cancellationToken);
        return View(model);
    }

    public async Task<IActionResult> ExportDateRange(DateTime fromDate, DateTime toDate, int? vendorId, CancellationToken cancellationToken)
    {
        var rows = await _reportService.GetDateRangeReportAsync(fromDate, toDate, vendorId, cancellationToken);
        return File(_csvExportService.ExportReportRows(rows), "text/csv", "date-range-report.csv");
    }
}
