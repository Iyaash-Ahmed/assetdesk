using AssetDesk.Web.Data;
using AssetDesk.Web.Infrastructure;
using AssetDesk.Web.Models;
using AssetDesk.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AssetDesk.Web.Controllers;

[Authorize(Roles = Roles.ItTeam)]
public class ReportsController : Controller
{
    private readonly AppDbContext _db;
    private readonly UserManager<ApplicationUser> _users;
    private readonly TimeProvider _clock;

    public ReportsController(AppDbContext db, UserManager<ApplicationUser> users, TimeProvider clock)
    {
        _db = db;
        _users = users;
        _clock = clock;
    }

    public async Task<IActionResult> Index()
    {
        var today = _clock.GetLocalNow().Date;
        var vm = new ReportsViewModel();

        // Small data set per organisation: aggregate in memory so the same code runs on SQL Server and SQLite.
        var assets = await _db.Assets.AsNoTracking()
            .Select(a => new { Category = a.Category!.Name, a.Status, a.PurchaseCost, Department = a.AssignedEmployee!.Department!.Name })
            .ToListAsync();

        vm.Categories = assets.GroupBy(a => a.Category).OrderBy(g => g.Key)
            .Select(g => new CategorySummary(g.Key, g.Count(),
                g.Count(a => a.Status is AssetStatus.Assigned or AssetStatus.Deployed), g.Count(a => a.Status == AssetStatus.InStock),
                g.Count(a => a.Status == AssetStatus.InRepair), g.Count(a => a.Status == AssetStatus.Retired),
                g.Where(a => a.Status != AssetStatus.Retired).Sum(a => a.PurchaseCost ?? 0)))
            .ToList();

        var employeeCounts = await _db.Departments.AsNoTracking()
            .Select(d => new { d.Name, Count = d.Employees.Count(e => e.IsActive) }).ToListAsync();
        vm.Departments = employeeCounts.OrderBy(d => d.Name)
            .Select(d =>
            {
                var owned = assets.Where(a => a.Department == d.Name && a.Status == AssetStatus.Assigned).ToList();
                return new DepartmentSummary(d.Name, d.Count, owned.Count, owned.Sum(a => a.PurchaseCost ?? 0));
            }).ToList();

        var since = _clock.GetUtcNow().UtcDateTime.AddDays(-30);
        var tickets = await _db.Tickets.AsNoTracking().Where(t => t.AssignedToId != null)
            .Select(t => new { t.AssignedToId, t.Status, t.CreatedAt, t.ResolvedAt }).ToListAsync();
        var techs = (await _users.GetUsersInRoleAsync(Roles.Technician)).Concat(await _users.GetUsersInRoleAsync(Roles.Admin))
            .DistinctBy(u => u.Id).ToList();
        vm.Technicians = techs.Select(u =>
            {
                var mine = tickets.Where(t => t.AssignedToId == u.Id).ToList();
                var resolved = mine.Where(t => t.ResolvedAt >= since).ToList();
                return new TechnicianSummary(u.FullName,
                    mine.Count(t => t.Status is TicketStatus.Open or TicketStatus.InProgress or TicketStatus.OnHold),
                    resolved.Count,
                    resolved.Count == 0 ? null : Math.Round(resolved.Average(t => (t.ResolvedAt!.Value - t.CreatedAt).TotalHours), 1));
            })
            .Where(t => t.Open > 0 || t.ResolvedLast30 > 0)
            .OrderByDescending(t => t.Open).ToList();

        vm.WarrantyExpired = await _db.Assets.AsNoTracking().Include(a => a.Category).Include(a => a.AssignedEmployee)
            .Where(a => a.Status != AssetStatus.Retired && a.WarrantyExpiry < today)
            .OrderBy(a => a.WarrantyExpiry).ToListAsync();

        var yearStart = new DateTime(today.Year, 1, 1);
        vm.MaintenanceCostThisYear = (await _db.MaintenanceRecords.Where(m => m.PerformedOn >= yearStart && m.Cost != null)
            .Select(m => m.Cost!.Value).ToListAsync()).Sum();

        return View(vm);
    }

    public async Task<IActionResult> Maintenance()
    {
        var rows = await _db.MaintenanceRecords.AsNoTracking().Include(m => m.Asset)
            .OrderByDescending(m => m.PerformedOn).ToListAsync();
        var csv = Csv.Build(
            new[] { "Date", "Asset tag", "Asset", "Type", "Description", "Cost (MVR)", "Performed by" },
            rows.Select(m => new object?[] { m.PerformedOn, m.Asset?.AssetTag, m.Asset?.Name, m.Type, m.Description, m.Cost, m.PerformedBy }));
        return File(csv, "text/csv", $"maintenance-{_clock.GetLocalNow():yyyyMMdd}.csv");
    }
}
