using AssetDesk.Web.Models;
using AssetDesk.Web.Services;
using Microsoft.AspNetCore.Mvc;

namespace AssetDesk.Web.Controllers;

public class DashboardController : Controller
{
    private readonly DashboardService _dashboard;

    public DashboardController(DashboardService dashboard) => _dashboard = dashboard;

    public async Task<IActionResult> Index()
    {
        // Staff users only work with their own support requests.
        if (!User.IsInRole(Roles.Admin) && !User.IsInRole(Roles.Technician))
            return RedirectToAction("Index", "Tickets");

        return View(await _dashboard.BuildAsync());
    }
}
