using Microsoft.AspNetCore.Mvc.Rendering;

namespace BankReadingSystem.Web.ViewModels;

public class DashboardViewModel
{
    public int SelectedMonth { get; set; }

    public int SelectedYear { get; set; }

    public List<SelectListItem> MonthOptions { get; set; } = new();

    public List<SelectListItem> YearOptions { get; set; } = new();

    public decimal PaymentsMadeToday { get; set; }

    public decimal MonthlyDebitTotal { get; set; }

    public decimal MonthlyCreditTotal { get; set; }

    public decimal NetCashFlow => MonthlyCreditTotal - MonthlyDebitTotal;

    public int TransactionCount { get; set; }

    public decimal ChargesTotal { get; set; }

    public int ChargeCount { get; set; }

    public List<DashboardVendorSummaryViewModel> TopVendors { get; set; } = new();

    public List<TransactionListItemViewModel> LastTransactions { get; set; } = new();

    public List<string> ChartLabels { get; set; } = new();

    public List<decimal> DebitSeries { get; set; } = new();

    public List<decimal> CreditSeries { get; set; } = new();
}

public class DashboardVendorSummaryViewModel
{
    public string VendorName { get; set; } = string.Empty;

    public int TransactionCount { get; set; }

    public decimal TotalDebit { get; set; }

    public decimal TotalCredit { get; set; }
}
