using Microsoft.AspNetCore.Mvc.Rendering;
using System.ComponentModel.DataAnnotations;

namespace BankReadingSystem.Web.ViewModels;

public class ReportFilterViewModel
{
    [Display(Name = "Vendor")]
    public int? VendorId { get; set; }

    [DataType(DataType.Date)]
    [Display(Name = "From Date")]
    public DateTime? FromDate { get; set; }

    [DataType(DataType.Date)]
    [Display(Name = "To Date")]
    public DateTime? ToDate { get; set; }

    public int? Month { get; set; }

    public int? Quarter { get; set; }

    public int? Year { get; set; }

    public List<SelectListItem> Vendors { get; set; } = new();

    public List<ReportRowViewModel> Rows { get; set; } = new();
}

public class ReportRowViewModel
{
    public DateTime TransactionDate { get; set; }

    public string VendorName { get; set; } = "Unmapped";

    public string Mode { get; set; } = string.Empty;

    public string ReferenceNumber { get; set; } = string.Empty;

    public string Narration { get; set; } = string.Empty;

    public decimal DebitAmount { get; set; }

    public decimal CreditAmount { get; set; }

    public decimal Balance { get; set; }
}

public class VendorReportSummaryViewModel
{
    public string VendorName { get; set; } = string.Empty;

    public int TransactionCount { get; set; }

    public decimal TotalDebit { get; set; }

    public decimal TotalCredit { get; set; }
}
