using AssetDesk.Web.Data;
using AssetDesk.Web.Infrastructure;
using AssetDesk.Web.Models;
using AssetDesk.Web.Services;
using AssetDesk.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace AssetDesk.Web.Controllers;

public class TicketsController : Controller
{
    private const int PageSize = 15;
    private static readonly TicketStatus[] OpenStatuses = { TicketStatus.Open, TicketStatus.InProgress, TicketStatus.OnHold };

    private readonly AppDbContext _db;
    private readonly TicketService _tickets;
    private readonly UserManager<ApplicationUser> _users;
    private readonly TimeProvider _clock;

    public TicketsController(AppDbContext db, TicketService tickets, UserManager<ApplicationUser> users, TimeProvider clock)
    {
        _db = db;
        _tickets = tickets;
        _users = users;
        _clock = clock;
    }

    private bool IsItTeam => User.IsInRole(Roles.Admin) || User.IsInRole(Roles.Technician);

    public async Task<IActionResult> Index(string? search, TicketStatus? status, TicketPriority? priority,
        TicketCategory? category, string view = "open", int page = 1)
    {
        var userId = _users.GetUserId(User)!;
        var query = Filter(search, status, priority, category, view, userId);

        // Most urgent first, then newest.
        query = query
            .OrderBy(t => t.Status == TicketStatus.Resolved || t.Status == TicketStatus.Closed ? 1 : 0)
            .ThenBy(t => t.Priority == TicketPriority.Critical ? 0 : t.Priority == TicketPriority.High ? 1
                       : t.Priority == TicketPriority.Medium ? 2 : 3)
            .ThenByDescending(t => t.CreatedAt);

        return View(new TicketListViewModel
        {
            Tickets = await PagedList<Ticket>.CreateAsync(query, page, PageSize),
            Search = search, Status = status, Priority = priority, Category = category, View = view, IsItTeam = IsItTeam,
        });
    }

    [Authorize(Roles = Roles.ItTeam)]
    public async Task<IActionResult> Export(string? search, TicketStatus? status, TicketPriority? priority,
        TicketCategory? category, string view = "all")
    {
        var rows = await Filter(search, status, priority, category, view, _users.GetUserId(User)!)
            .OrderByDescending(t => t.CreatedAt).ToListAsync();
        var csv = Csv.Build(
            new[] { "Ticket", "Title", "Category", "Priority", "Status", "Asset", "Requested for", "Requested by",
                    "Assigned to", "Created", "Resolved", "Hours to resolve", "Resolution" },
            rows.Select(t => new object?[]
            {
                t.Number, t.Title, t.Category, t.Priority, t.Status, t.Asset?.AssetTag, t.Employee?.FullName,
                t.RequestedBy?.FullName, t.AssignedTo?.FullName, t.CreatedAt.ToLocalTime(), t.ResolvedAt?.ToLocalTime(),
                t.ResolvedAt.HasValue ? Math.Round((t.ResolvedAt.Value - t.CreatedAt).TotalHours, 1) : null, t.Resolution,
            }));
        return File(csv, "text/csv", $"tickets-{_clock.GetLocalNow():yyyyMMdd}.csv");
    }

    private IQueryable<Ticket> Filter(string? search, TicketStatus? status, TicketPriority? priority,
        TicketCategory? category, string view, string userId)
    {
        var query = _db.Tickets.AsNoTracking()
            .Include(t => t.Asset).Include(t => t.Employee)
            .Include(t => t.AssignedTo).Include(t => t.RequestedBy)
            .AsQueryable();

        if (!IsItTeam) query = query.Where(t => t.RequestedById == userId);

        query = view switch
        {
            "mine" when IsItTeam => query.Where(t => t.AssignedToId == userId && OpenStatuses.Contains(t.Status)),
            "unassigned" when IsItTeam => query.Where(t => t.AssignedToId == null && OpenStatuses.Contains(t.Status)),
            "closed" => query.Where(t => !OpenStatuses.Contains(t.Status)),
            "all" => query,
            _ => query.Where(t => OpenStatuses.Contains(t.Status)),
        };

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim();
            query = query.Where(t => t.Number.Contains(s) || t.Title.Contains(s) || t.Description.Contains(s)
                                     || (t.Asset != null && t.Asset.AssetTag.Contains(s))
                                     || (t.Employee != null && t.Employee.FullName.Contains(s)));
        }
        if (status.HasValue) query = query.Where(t => t.Status == status);
        if (priority.HasValue) query = query.Where(t => t.Priority == priority);
        if (category.HasValue) query = query.Where(t => t.Category == category);
        return query;
    }

    public async Task<IActionResult> Details(int id)
    {
        var ticket = await LoadTicketAsync(id);
        if (ticket is null) return NotFound();
        if (!CanView(ticket)) return Forbid();

        return View(new TicketDetailsViewModel
        {
            Ticket = ticket,
            IsItTeam = IsItTeam,
            Technicians = IsItTeam ? await TechnicianListAsync(ticket.AssignedToId) : Enumerable.Empty<SelectListItem>(),
        });
    }

    [HttpGet]
    public async Task<IActionResult> Create(int? assetId)
    {
        var vm = new TicketFormViewModel { AssetId = assetId, IsItTeam = IsItTeam };
        if (assetId.HasValue)
        {
            var asset = await _db.Assets.FindAsync(assetId);
            vm.EmployeeId = asset?.AssignedEmployeeId;
        }
        await FillListsAsync(vm);
        return View("Form", vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(TicketFormViewModel model)
    {
        if (!ModelState.IsValid)
        {
            model.IsItTeam = IsItTeam;
            await FillListsAsync(model);
            return View("Form", model);
        }

        var user = await _users.GetUserAsync(User);
        if (user is null) return Challenge();

        var ticket = new Ticket
        {
            Title = model.Title.Trim(), Description = model.Description.Trim(), Category = model.Category,
            Priority = model.Priority, AssetId = model.AssetId,
            EmployeeId = IsItTeam ? model.EmployeeId : null,
        };
        await _tickets.CreateAsync(ticket, user.Id);

        if (IsItTeam && !string.IsNullOrEmpty(model.AssignedToId))
            await _tickets.AssignAsync(ticket, model.AssignedToId, user);

        TempData["Success"] = $"Ticket {ticket.Number} created.";
        return RedirectToAction(nameof(Details), new { id = ticket.Id });
    }

    [Authorize(Roles = Roles.ItTeam)]
    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var t = await _db.Tickets.FindAsync(id);
        if (t is null) return NotFound();
        var vm = new TicketFormViewModel
        {
            Id = t.Id, Title = t.Title, Description = t.Description, Category = t.Category, Priority = t.Priority,
            AssetId = t.AssetId, EmployeeId = t.EmployeeId, AssignedToId = t.AssignedToId, IsItTeam = true,
        };
        await FillListsAsync(vm);
        ViewBag.Number = t.Number;
        return View("Form", vm);
    }

    [Authorize(Roles = Roles.ItTeam)]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, TicketFormViewModel model)
    {
        if (id != model.Id) return BadRequest();
        var ticket = await _db.Tickets.FindAsync(id);
        if (ticket is null) return NotFound();
        if (!ModelState.IsValid)
        {
            model.IsItTeam = true;
            await FillListsAsync(model);
            ViewBag.Number = ticket.Number;
            return View("Form", model);
        }

        var user = await _users.GetUserAsync(User);
        ticket.Title = model.Title.Trim();
        ticket.Description = model.Description.Trim();
        ticket.Category = model.Category;
        ticket.Priority = model.Priority;
        ticket.AssetId = model.AssetId;
        ticket.EmployeeId = model.EmployeeId;
        ticket.UpdatedAt = _clock.GetUtcNow().UtcDateTime;
        await _db.SaveChangesAsync();

        var newTech = string.IsNullOrEmpty(model.AssignedToId) ? null : model.AssignedToId;
        if (newTech != ticket.AssignedToId) await _tickets.AssignAsync(ticket, newTech, user!);

        TempData["Success"] = $"Ticket {ticket.Number} updated.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Comment(int id, TicketDetailsViewModel model)
    {
        var ticket = await _db.Tickets.FindAsync(id);
        if (ticket is null) return NotFound();
        if (!CanView(ticket)) return Forbid();

        if (string.IsNullOrWhiteSpace(model.NewComment))
        {
            TempData["Error"] = "Write something before posting an update.";
            return RedirectToAction(nameof(Details), new { id });
        }

        var user = await _users.GetUserAsync(User);
        await _tickets.AddCommentAsync(ticket, model.NewComment, user!);

        // A reply from the requester re-opens a ticket that was waiting on them.
        if (!IsItTeam && ticket.Status is TicketStatus.Resolved or TicketStatus.OnHold)
            await _tickets.ChangeStatusAsync(ticket, TicketStatus.Open, null, user!);

        TempData["Success"] = "Update posted.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [Authorize(Roles = Roles.ItTeam)]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SetStatus(int id, TicketStatus status, string? resolution)
    {
        var ticket = await _db.Tickets.FindAsync(id);
        if (ticket is null) return NotFound();
        if (status is TicketStatus.Resolved or TicketStatus.Closed && string.IsNullOrWhiteSpace(resolution)
            && string.IsNullOrWhiteSpace(ticket.Resolution))
        {
            TempData["Error"] = "Add a short resolution note before resolving the ticket.";
            return RedirectToAction(nameof(Details), new { id });
        }
        var user = await _users.GetUserAsync(User);
        await _tickets.ChangeStatusAsync(ticket, status, resolution, user!);
        TempData["Success"] = $"Ticket marked as {status.DisplayName().ToLowerInvariant()}.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [Authorize(Roles = Roles.ItTeam)]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Assign(int id, string? technicianId, bool toMe = false)
    {
        var ticket = await _db.Tickets.FindAsync(id);
        if (ticket is null) return NotFound();
        var user = await _users.GetUserAsync(User);
        var target = toMe ? user!.Id : string.IsNullOrEmpty(technicianId) ? null : technicianId;
        await _tickets.AssignAsync(ticket, target, user!);
        TempData["Success"] = target is null ? "Ticket unassigned." : "Ticket assigned.";
        return RedirectToAction(nameof(Details), new { id });
    }

    // ------------------------------------------------------------------ helpers

    private bool CanView(Ticket t) => IsItTeam || t.RequestedById == _users.GetUserId(User);

    private Task<Ticket?> LoadTicketAsync(int id) =>
        _db.Tickets.AsNoTracking()
            .Include(t => t.Asset).ThenInclude(a => a!.Category)
            .Include(t => t.Employee).ThenInclude(e => e!.Department)
            .Include(t => t.RequestedBy).Include(t => t.AssignedTo)
            .Include(t => t.Comments.OrderBy(c => c.CreatedAt)).ThenInclude(c => c.Author)
            .AsSplitQuery()
            .FirstOrDefaultAsync(t => t.Id == id);

    private async Task FillListsAsync(TicketFormViewModel vm)
    {
        vm.Assets = await _db.Assets.Where(a => a.Status != AssetStatus.Retired || a.Id == vm.AssetId)
            .OrderBy(a => a.AssetTag)
            .Select(a => new SelectListItem(a.AssetTag + " - " + a.Name + (a.Model != null ? " (" + a.Model + ")" : ""),
                a.Id.ToString(), a.Id == vm.AssetId))
            .ToListAsync();
        if (vm.IsItTeam)
        {
            vm.Employees = await _db.Employees.Where(e => e.IsActive || e.Id == vm.EmployeeId).OrderBy(e => e.FullName)
                .Select(e => new SelectListItem(e.FullName + " (" + e.Department!.Name + ")", e.Id.ToString(), e.Id == vm.EmployeeId))
                .ToListAsync();
            vm.Technicians = await TechnicianListAsync(vm.AssignedToId);
        }
    }

    private async Task<IEnumerable<SelectListItem>> TechnicianListAsync(string? selected)
    {
        var techs = await _users.GetUsersInRoleAsync(Roles.Technician);
        var admins = await _users.GetUsersInRoleAsync(Roles.Admin);
        return techs.Concat(admins).Where(u => u.IsActive).DistinctBy(u => u.Id).OrderBy(u => u.FullName)
            .Select(u => new SelectListItem(u.FullName, u.Id, u.Id == selected));
    }
}
