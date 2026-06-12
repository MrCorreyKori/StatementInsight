using System.ComponentModel.DataAnnotations;

namespace BankReadingSystem.Web.ViewModels;

public class VendorFormViewModel
{
    public int VendorId { get; set; }

    [Required]
    [Display(Name = "Vendor Name")]
    public string VendorName { get; set; } = string.Empty;

    [Required]
    [Display(Name = "Account Number")]
    public string AccountNumber { get; set; } = string.Empty;

    [Display(Name = "IFSC Code")]
    public string? IFSCCode { get; set; }

    [Required]
    [StringLength(4, MinimumLength = 4)]
    [Display(Name = "Account Last 4 Digits")]
    public string AccountLast4Digits { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;
}

public class VendorListItemViewModel
{
    public int VendorId { get; set; }

    public string VendorName { get; set; } = string.Empty;

    public string AccountNumber { get; set; } = string.Empty;

    public string? IFSCCode { get; set; }

    public string AccountLast4Digits { get; set; } = string.Empty;

    public bool IsActive { get; set; }

    public int TransactionCount { get; set; }
}

public class VendorRemapResultViewModel
{
    public int TransactionsScanned { get; set; }

    public int TransactionsUpdated { get; set; }

    public int TransactionsRemainingUnmapped { get; set; }
}
