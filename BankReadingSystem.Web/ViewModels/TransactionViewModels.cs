using Microsoft.AspNetCore.Mvc.Rendering;
using System.ComponentModel.DataAnnotations;

namespace BankReadingSystem.Web.ViewModels;

public class TransactionListItemViewModel
{
    public long TransactionId { get; set; }

    public DateTime TransactionDate { get; set; }

    public int? VendorId { get; set; }

    public string VendorName { get; set; } = "Unmapped";

    public string? VendorDisplayName { get; set; }

    public string VendorStatus => VendorId.HasValue
        ? "Mapped Vendor"
        : string.IsNullOrWhiteSpace(VendorDisplayName)
            ? "Unmapped"
            : "Temporary Vendor";

    public string Mode { get; set; } = string.Empty;

    public string ReferenceNumber { get; set; } = string.Empty;

    public string Narration { get; set; } = string.Empty;

    public decimal DebitAmount { get; set; }

    public decimal CreditAmount { get; set; }

    public decimal Balance { get; set; }

    public bool IsCharge { get; set; }
}

public class TransactionVendorEditViewModel
{
    public long TransactionId { get; set; }

    [Required]
    public string AssignmentType { get; set; } = "Existing";

    [Display(Name = "Existing Vendor")]
    public int? VendorId { get; set; }

    [StringLength(200)]
    [Display(Name = "Temporary Vendor Name")]
    public string? VendorDisplayName { get; set; }

    public string? ReturnUrl { get; set; }

    public List<SelectListItem> Vendors { get; set; } = new();
}

public class SearchViewModel
{
    [Display(Name = "Search")]
    public string? Query { get; set; }

    [Display(Name = "Include Charges")]
    public bool IncludeCharges { get; set; }

    public List<TransactionListItemViewModel> Results { get; set; } = new();
}

public class LastNTransactionsViewModel
{
    [Display(Name = "Vendor")]
    public int? VendorId { get; set; }

    [Range(1, 500)]
    [Display(Name = "N Value")]
    public int Count { get; set; } = 10;

    [Display(Name = "Transaction Type")]
    public string TransactionType { get; set; } = "Both";

    public List<SelectListItem> Vendors { get; set; } = new();

    public List<TransactionListItemViewModel> Results { get; set; } = new();
}
