using System.ComponentModel.DataAnnotations;

namespace BankReadingSystem.Web.Models;

public class StatementUpload
{
    public int StatementUploadId { get; set; }

    [Required]
    [StringLength(255)]
    public string FileName { get; set; } = string.Empty;

    public DateTime StatementFromDate { get; set; }

    public DateTime StatementToDate { get; set; }

    public DateTime UploadedDate { get; set; } = DateTime.UtcNow;

    [Required]
    [StringLength(256)]
    public string UploadedBy { get; set; } = string.Empty;

    public int ImportedTransactionCount { get; set; }

    public ICollection<Transaction> Transactions { get; set; } = new List<Transaction>();
}
