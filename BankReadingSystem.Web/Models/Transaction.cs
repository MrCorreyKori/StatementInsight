using System.ComponentModel.DataAnnotations;

namespace BankReadingSystem.Web.Models;

public class Transaction
{
    public long TransactionId { get; set; }

    public int StatementUploadId { get; set; }

    public DateTime TransactionDate { get; set; }

    public DateTime ValueDate { get; set; }

    [Required]
    [StringLength(100)]
    public string ReferenceNumber { get; set; } = string.Empty;

    [Required]
    [StringLength(1000)]
    public string Narration { get; set; } = string.Empty;

    [Required]
    [StringLength(30)]
    public string Mode { get; set; } = string.Empty;

    public decimal DebitAmount { get; set; }

    public decimal CreditAmount { get; set; }

    public decimal Balance { get; set; }

    public int? VendorId { get; set; }

    [StringLength(200)]
    public string? VendorDisplayName { get; set; }

    public bool IsCharge { get; set; }

    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;

    public StatementUpload StatementUpload { get; set; } = default!;

    public Vendor? Vendor { get; set; }
}
