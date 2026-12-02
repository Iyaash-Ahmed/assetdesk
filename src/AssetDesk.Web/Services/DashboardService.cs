using AssetDesk.Web.Data;
using AssetDesk.Web.Models;
using AssetDesk.Web.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace AssetDesk.Web.Services;

public class DashboardService
{
    private readonly AppDbContext _db;
    private readonly TimeProvider _clock;

    public DashboardService(AppDbContext db, TimeProvider clock)
    {
        _db = db;
        _clock = clock;
    }

    public async Task<DashboardViewModel> BuildAsync()
    {
        var today = _clock.GetLocalNow().Date;
        var vm = new DashboardViewModel();

        var statusCounts = await _db.Assets.GroupBy(a => a.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() }).ToListAsync();
        vm.TotalAssets = statusCounts.Sum(x => x.Count);
        vm.AssetsByStatus = Enum.GetValues<AssetStatus>()
            .ToDictionary(s => s, s => statusCounts.FirstOrDefault(x => x.Status == s)?.Count ?? 0);

        var byCategory = await _db.Assets.Where(a => a.Status != AssetStatus.Retired)
            .GroupBy(a => a.Category!.Name)
            .Select(g => new { Name = g.Key, Count = g.Count() })
            .ToListAsync();
        vm.AssetsByCategory = byCategory.OrderByDescending(x => x.Count).ThenBy(x => x.Name)
            .Select(x => new LabelCount(x.Name, x.Count)).ToList();

        // Sum on the client: SQLite cannot aggregate decimal columns natively.
        var costs = await _db.Assets.Where(a => a.Status != AssetStatus.Retired && a.PurchaseCost != null)
            .Select(a => a.PurchaseCost!.Value).ToListAsync();
        vm.ActiveAssetValue = costs.Sum();

        var ticketCounts = await _db.Tickets.GroupBy(t => t.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() }).ToListAsync();
        vm.TicketsByStatus = Enum.GetValues<TicketStatus>()
            .ToDictionary(s => s, s => ticketCounts.FirstOrDefault(x => x.Status == s)?.Count ?? 0);
        vm.OpenTickets = vm.TicketsByStatus[TicketStatus.Open] + vm.TicketsByStatus[TicketStatus.InProgress] + vm.TicketsByStatus[TicketStatus.OnHold];

        var openStatuses = new[] { TicketStatus.Open, TicketStatus.InProgress, TicketStatus.OnHold };
        vm.UrgentOpenTickets = await _db.Tickets.CountAsync(t => openStatuses.Contains(t.Status)
            && (t.Priority == TicketPriority.High || t.Priority == TicketPriority.Critical));
        vm.UnassignedTickets = await _db.Tickets.CountAsync(t => openStatuses.Contains(t.Status) && t.AssignedToId == null);

        var since = _clock.GetUtcNow().UtcDateTime.AddDays(-30);
        var resolved = await _db.Tickets.Where(t => t.ResolvedAt != null && t.ResolvedAt >= since)
            .Select(t => new { t.CreatedAt, ResolvedAt = t.ResolvedAt!.Value }).ToListAsync();
        vm.ResolvedLast30Days = resolved.Count;
        vm.AverageResolutionHours = resolved.Count == 0 ? null
            : Math.Round(resolved.Average(r => (r.ResolvedAt - r.CreatedAt).TotalHours), 1);

        var horizon = today.AddDays(60);
        vm.ExpiringWarranties = await _db.Assets.Include(a => a.Category)
            .Where(a => a.Status != AssetStatus.Retired && a.WarrantyExpiry != null
                        && a.WarrantyExpiry >= today && a.WarrantyExpiry <= horizon)
            .OrderBy(a => a.WarrantyExpiry).Take(6).ToListAsync();

        vm.RecentTickets = await _db.Tickets.Include(t => t.AssignedTo).Include(t => t.Employee)
            .OrderByDescending(t => t.CreatedAt).Take(6).ToListAsync();

        // Tickets opened per week, last 8 weeks
        var weekStart = today.AddDays(-(int)today.DayOfWeek).AddDays(-7 * 7);
        var created = await _db.Tickets.Where(t => t.CreatedAt >= weekStart.ToUniversalTime())
            .Select(t => t.CreatedAt).ToListAsync();
        for (var i = 0; i < 8; i++)
        {
            var from = weekStart.AddDays(7 * i);
            var to = from.AddDays(7);
            vm.TicketsPerWeek.Add(new LabelCount(from.ToString("dd MMM"),
                created.Count(c => c.ToLocalTime() >= from && c.ToLocalTime() < to)));
        }
        return vm;
    }
}
