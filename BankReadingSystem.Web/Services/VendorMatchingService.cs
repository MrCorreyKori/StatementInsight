using BankReadingSystem.Web.Data;
using BankReadingSystem.Web.Models;
using Microsoft.EntityFrameworkCore;
using System.Text.RegularExpressions;

namespace BankReadingSystem.Web.Services;

public interface IVendorMatchingService
{
    Task<int?> MatchVendorIdAsync(string narration, CancellationToken cancellationToken = default);
}

public class VendorMatchingService : IVendorMatchingService
{
    private readonly ApplicationDbContext _context;

    public VendorMatchingService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<int?> MatchVendorIdAsync(string narration, CancellationToken cancellationToken = default)
    {
        var normalizedNarration = Normalize(narration);
        var vendors = await _context.Vendors
            .AsNoTracking()
            .Where(v => v.IsActive)
            .ToListAsync(cancellationToken);

        var narrationDigits = Regex.Replace(narration, "\\D", string.Empty);

        var fullAccountMatch = vendors.FirstOrDefault(v =>
            !string.IsNullOrWhiteSpace(v.AccountNumber)
            && narrationDigits.Contains(Regex.Replace(v.AccountNumber, "\\D", string.Empty)));
        if (fullAccountMatch is not null)
        {
            return fullAccountMatch.VendorId;
        }

        var maskedLast4Match = vendors.FirstOrDefault(v =>
            !string.IsNullOrWhiteSpace(v.AccountLast4Digits)
            && Regex.IsMatch(narration, $@"\*{{2,}}\D*{Regex.Escape(v.AccountLast4Digits)}\b"));
        if (maskedLast4Match is not null)
        {
            return maskedLast4Match.VendorId;
        }

        var ifscLast4Match = vendors.FirstOrDefault(v =>
            !string.IsNullOrWhiteSpace(v.IFSCCode)
            && normalizedNarration.Contains(Normalize(v.IFSCCode))
            && narrationDigits.Contains(v.AccountLast4Digits));
        if (ifscLast4Match is not null)
        {
            return ifscLast4Match.VendorId;
        }

        var vendorNameMatch = vendors.FirstOrDefault(v =>
            normalizedNarration.Contains(Normalize(v.VendorName)));

        return vendorNameMatch?.VendorId;
    }

    private static string Normalize(string value)
        => Regex.Replace(value.ToUpperInvariant(), "\\s+", " ").Trim();
}
