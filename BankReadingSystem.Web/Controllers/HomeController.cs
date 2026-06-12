using BankReadingSystem.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BankReadingSystem.Web.Controllers;

[Authorize]
public class HomeController : Controller
{
    private readonly IDashboardService _dashboardService;

    public HomeController(IDashboardService dashboardService)
    {
        _dashboardService = dashboardService;
    }

    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var today = DateTime.Today;
        return View(await _dashboardService.GetDashboardAsync(today.Month, today.Year, cancellationToken));
    }

    public async Task<IActionResult> DashboardData(int month, int year, CancellationToken cancellationToken)
    {
        if (month is < 1 or > 12 || year < 2000)
        {
            return BadRequest();
        }

        return Json(await _dashboardService.GetDashboardAsync(month, year, cancellationToken));
    }

    [AllowAnonymous]
    public IActionResult Privacy()
        => View();
}
