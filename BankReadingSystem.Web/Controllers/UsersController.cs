using BankReadingSystem.Web.Models;
using BankReadingSystem.Web.Security;
using BankReadingSystem.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace BankReadingSystem.Web.Controllers;

[Authorize(Roles = ApplicationRoles.Admin)]
public class UsersController : Controller
{
    private readonly RoleManager<IdentityRole> _roleManager;
    private readonly UserManager<ApplicationUser> _userManager;

    public UsersController(UserManager<ApplicationUser> userManager, RoleManager<IdentityRole> roleManager)
    {
        _userManager = userManager;
        _roleManager = roleManager;
    }

    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var users = await _userManager.Users
            .AsNoTracking()
            .OrderBy(u => u.FirstName)
            .ThenBy(u => u.LastName)
            .ThenBy(u => u.UserName)
            .ToListAsync(cancellationToken);

        var model = new List<UserListItemViewModel>();
        var now = DateTimeOffset.UtcNow;
        foreach (var user in users)
        {
            var roles = await _userManager.GetRolesAsync(user);
            model.Add(new UserListItemViewModel
            {
                Id = user.Id,
                FullName = GetDisplayName(user),
                UserName = user.UserName ?? string.Empty,
                Email = user.Email ?? string.Empty,
                Role = roles.FirstOrDefault() ?? "Unassigned",
                IsLocked = user.LockoutEnd.HasValue && user.LockoutEnd.Value > now,
                CreatedDate = user.CreatedDate
            });
        }

        return View(model);
    }

    public IActionResult Create()
    {
        return View(new UserCreateViewModel
        {
            RoleOptions = BuildRoleOptions()
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(UserCreateViewModel model)
    {
        await ValidateRoleAsync(model.Role);
        if (!ModelState.IsValid)
        {
            model.RoleOptions = BuildRoleOptions(model.Role);
            return View(model);
        }

        var user = new ApplicationUser
        {
            FirstName = model.FirstName.Trim(),
            LastName = model.LastName.Trim(),
            UserName = model.Username.Trim(),
            Email = model.Email.Trim(),
            EmailConfirmed = true,
            LockoutEnabled = true,
            CreatedDate = DateTime.UtcNow
        };

        var createResult = await _userManager.CreateAsync(user, model.Password);
        if (!createResult.Succeeded)
        {
            AddIdentityErrors(createResult);
            model.RoleOptions = BuildRoleOptions(model.Role);
            return View(model);
        }

        var roleResult = await _userManager.AddToRoleAsync(user, model.Role);
        if (!roleResult.Succeeded)
        {
            AddIdentityErrors(roleResult);
            model.RoleOptions = BuildRoleOptions(model.Role);
            return View(model);
        }

        TempData["StatusMessage"] = "User created successfully.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Edit(string id)
    {
        var user = await _userManager.FindByIdAsync(id);
        if (user is null)
        {
            return NotFound();
        }

        var role = (await _userManager.GetRolesAsync(user)).FirstOrDefault() ?? string.Empty;
        return View(new UserEditViewModel
        {
            Id = user.Id,
            FirstName = user.FirstName,
            LastName = user.LastName,
            Username = user.UserName ?? string.Empty,
            Email = user.Email ?? string.Empty,
            Role = role,
            RoleOptions = BuildRoleOptions(role)
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(string id, UserEditViewModel model)
    {
        if (id != model.Id)
        {
            return BadRequest();
        }

        await ValidateRoleAsync(model.Role);
        if (!ModelState.IsValid)
        {
            model.RoleOptions = BuildRoleOptions(model.Role);
            return View(model);
        }

        var user = await _userManager.FindByIdAsync(id);
        if (user is null)
        {
            return NotFound();
        }

        user.FirstName = model.FirstName.Trim();
        user.LastName = model.LastName.Trim();
        user.EmailConfirmed = true;

        var usernameResult = await _userManager.SetUserNameAsync(user, model.Username.Trim());
        if (!usernameResult.Succeeded)
        {
            AddIdentityErrors(usernameResult);
            model.RoleOptions = BuildRoleOptions(model.Role);
            return View(model);
        }

        var emailResult = await _userManager.SetEmailAsync(user, model.Email.Trim());
        if (!emailResult.Succeeded)
        {
            AddIdentityErrors(emailResult);
            model.RoleOptions = BuildRoleOptions(model.Role);
            return View(model);
        }

        var updateResult = await _userManager.UpdateAsync(user);
        if (!updateResult.Succeeded)
        {
            AddIdentityErrors(updateResult);
            model.RoleOptions = BuildRoleOptions(model.Role);
            return View(model);
        }

        var existingRoles = await _userManager.GetRolesAsync(user);
        var removeResult = await _userManager.RemoveFromRolesAsync(user, existingRoles);
        if (!removeResult.Succeeded)
        {
            AddIdentityErrors(removeResult);
            model.RoleOptions = BuildRoleOptions(model.Role);
            return View(model);
        }

        var addRoleResult = await _userManager.AddToRoleAsync(user, model.Role);
        if (!addRoleResult.Succeeded)
        {
            AddIdentityErrors(addRoleResult);
            model.RoleOptions = BuildRoleOptions(model.Role);
            return View(model);
        }

        TempData["StatusMessage"] = "User updated successfully.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> ResetPassword(string id)
    {
        var user = await _userManager.FindByIdAsync(id);
        if (user is null)
        {
            return NotFound();
        }

        return View(new UserResetPasswordViewModel
        {
            Id = user.Id,
            FullName = GetDisplayName(user)
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPassword(string id, UserResetPasswordViewModel model)
    {
        if (id != model.Id)
        {
            return BadRequest();
        }

        var user = await _userManager.FindByIdAsync(id);
        if (user is null)
        {
            return NotFound();
        }

        model.FullName = GetDisplayName(user);
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var token = await _userManager.GeneratePasswordResetTokenAsync(user);
        var result = await _userManager.ResetPasswordAsync(user, token, model.Password);
        if (!result.Succeeded)
        {
            AddIdentityErrors(result);
            return View(model);
        }

        await _userManager.ResetAccessFailedCountAsync(user);
        TempData["StatusMessage"] = "Password reset successfully.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Lock(string id)
    {
        if (IsCurrentUser(id))
        {
            TempData["StatusMessage"] = "You cannot lock your own account.";
            return RedirectToAction(nameof(Index));
        }

        var user = await _userManager.FindByIdAsync(id);
        if (user is null)
        {
            return NotFound();
        }

        await _userManager.SetLockoutEnabledAsync(user, true);
        await _userManager.SetLockoutEndDateAsync(user, DateTimeOffset.UtcNow.AddYears(100));
        TempData["StatusMessage"] = "User locked successfully.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Unlock(string id)
    {
        var user = await _userManager.FindByIdAsync(id);
        if (user is null)
        {
            return NotFound();
        }

        await _userManager.SetLockoutEndDateAsync(user, null);
        await _userManager.ResetAccessFailedCountAsync(user);
        TempData["StatusMessage"] = "User unlocked successfully.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Delete(string id)
    {
        var user = await _userManager.FindByIdAsync(id);
        if (user is null)
        {
            return NotFound();
        }

        return View(new UserDeleteViewModel
        {
            Id = user.Id,
            FullName = GetDisplayName(user),
            UserName = user.UserName ?? string.Empty,
            Email = user.Email ?? string.Empty
        });
    }

    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(string id)
    {
        if (IsCurrentUser(id))
        {
            TempData["StatusMessage"] = "You cannot delete your own account.";
            return RedirectToAction(nameof(Index));
        }

        var user = await _userManager.FindByIdAsync(id);
        if (user is null)
        {
            return NotFound();
        }

        var result = await _userManager.DeleteAsync(user);
        if (!result.Succeeded)
        {
            AddIdentityErrors(result);
            return View(new UserDeleteViewModel
            {
                Id = user.Id,
                FullName = GetDisplayName(user),
                UserName = user.UserName ?? string.Empty,
                Email = user.Email ?? string.Empty
            });
        }

        TempData["StatusMessage"] = "User deleted successfully.";
        return RedirectToAction(nameof(Index));
    }

    private IEnumerable<SelectListItem> BuildRoleOptions(string? selectedRole = null)
        => ApplicationRoles.All.Select(role => new SelectListItem(role, role, role == selectedRole));

    private async Task ValidateRoleAsync(string role)
    {
        if (string.IsNullOrWhiteSpace(role) || !await _roleManager.RoleExistsAsync(role))
        {
            ModelState.AddModelError(nameof(UserCreateViewModel.Role), "Select a valid role.");
        }
    }

    private bool IsCurrentUser(string id)
        => _userManager.GetUserId(User) == id;

    private static string GetDisplayName(ApplicationUser user)
        => string.IsNullOrWhiteSpace(user.FullName)
            ? user.Email ?? user.UserName ?? "Unknown user"
            : user.FullName;

    private void AddIdentityErrors(IdentityResult result)
    {
        foreach (var error in result.Errors)
        {
            ModelState.AddModelError(string.Empty, error.Description);
        }
    }
}
