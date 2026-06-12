using BankReadingSystem.Web.Models;
using BankReadingSystem.Web.Security;
using Microsoft.AspNetCore.Identity;

namespace BankReadingSystem.Web.Data;

public interface IIdentitySeeder
{
    Task SeedAsync();
}

public class IdentitySeeder : IIdentitySeeder
{
    private readonly IConfiguration _configuration;
    private readonly RoleManager<IdentityRole> _roleManager;
    private readonly UserManager<ApplicationUser> _userManager;

    public IdentitySeeder(
        IConfiguration configuration,
        RoleManager<IdentityRole> roleManager,
        UserManager<ApplicationUser> userManager)
    {
        _configuration = configuration;
        _roleManager = roleManager;
        _userManager = userManager;
    }

    public async Task SeedAsync()
    {
        foreach (var role in ApplicationRoles.All)
        {
            if (!await _roleManager.RoleExistsAsync(role))
            {
                var result = await _roleManager.CreateAsync(new IdentityRole(role));
                if (!result.Succeeded)
                {
                    throw new InvalidOperationException($"Unable to seed role '{role}': {FormatErrors(result)}");
                }
            }
        }

        var username = _configuration["AdminUser:Username"] ?? "admin";
        var email = _configuration["AdminUser:Email"] ?? "admin@bankreadingsystem.local";
        var password = _configuration["AdminUser:Password"];

        if (string.IsNullOrWhiteSpace(password))
        {
            return;
        }

        var admin = await _userManager.FindByEmailAsync(email);
        if (admin is null)
        {
            admin = new ApplicationUser
            {
                FirstName = "System",
                LastName = "Administrator",
                UserName = username,
                Email = email,
                EmailConfirmed = true,
                LockoutEnabled = true,
                CreatedDate = DateTime.UtcNow
            };

            var result = await _userManager.CreateAsync(admin, password);
            if (!result.Succeeded)
            {
                throw new InvalidOperationException($"Unable to seed admin user: {FormatErrors(result)}");
            }
        }
        else
        {
            var shouldUpdateAdmin = false;
            if (string.IsNullOrWhiteSpace(admin.FirstName))
            {
                admin.FirstName = "System";
                shouldUpdateAdmin = true;
            }

            if (string.IsNullOrWhiteSpace(admin.LastName))
            {
                admin.LastName = "Administrator";
                shouldUpdateAdmin = true;
            }

            if (string.IsNullOrWhiteSpace(admin.UserName))
            {
                admin.UserName = username;
                shouldUpdateAdmin = true;
            }

            if (admin.CreatedDate == default)
            {
                admin.CreatedDate = DateTime.UtcNow;
                shouldUpdateAdmin = true;
            }

            if (shouldUpdateAdmin)
            {
                var updateResult = await _userManager.UpdateAsync(admin);
                if (!updateResult.Succeeded)
                {
                    throw new InvalidOperationException($"Unable to update seeded admin user: {FormatErrors(updateResult)}");
                }
            }
        }

        if (!await _userManager.IsInRoleAsync(admin, ApplicationRoles.Admin))
        {
            var roleResult = await _userManager.AddToRoleAsync(admin, ApplicationRoles.Admin);
            if (!roleResult.Succeeded)
            {
                throw new InvalidOperationException($"Unable to add seeded admin user to Admin role: {FormatErrors(roleResult)}");
            }
        }
    }

    private static string FormatErrors(IdentityResult result)
        => string.Join(", ", result.Errors.Select(e => e.Description));
}
