using System.ComponentModel.DataAnnotations;

namespace BankReadingSystem.Web.Models;

public class Vendor
{
    public int VendorId { get; set; }

    [Required]
    [StringLength(200)]
    public string VendorName { get; set; } = string.Empty;

    [Required]
    [StringLength(50)]
    public string AccountNumber { get; set; } = string.Empty;

    [StringLength(20)]
    public string? IFSCCode { get; set; }

    [Required]
    [StringLength(4, MinimumLength = 4)]
    public string AccountLast4Digits { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;

    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;

    public ICollection<Transaction> Transactions { get; set; } = new List<Transaction>();
}
