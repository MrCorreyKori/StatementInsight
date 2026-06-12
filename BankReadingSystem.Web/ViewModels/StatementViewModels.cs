using System.ComponentModel.DataAnnotations;
using BankReadingSystem.Web.Services;
using Microsoft.AspNetCore.Http;

namespace BankReadingSystem.Web.ViewModels;

public class StatementUploadViewModel
{
    [Required]
    [Display(Name = "Canara Bank Statement (CSV or PDF)")]
    public IFormFile? StatementPdf { get; set; }
}

public class StatementUploadResultViewModel
{
    public int StatementUploadId { get; set; }

    public string FileName { get; set; } = string.Empty;

    public int ParsedTransactionCount { get; set; }

    public int ImportedTransactionCount { get; set; }

    public int SkippedDuplicateCount { get; set; }

    public int ChargeCount { get; set; }

    public ImportValidationResult ValidationResult { get; set; } = new();
}

public class StatementUploadListItemViewModel
{
    public int StatementUploadId { get; set; }

    public string FileName { get; set; } = string.Empty;

    public DateTime StatementFromDate { get; set; }

    public DateTime StatementToDate { get; set; }

    public DateTime UploadedDate { get; set; }

    public string UploadedBy { get; set; } = string.Empty;

    public int ImportedTransactionCount { get; set; }
}
