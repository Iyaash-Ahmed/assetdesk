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

[Authorize(Roles = Roles.ItTeam)]
public class AssetsController : Controller
{
    private const int PageSize = 15;
    private readonly AppDbContext _db;
    private readonly AssetService _assets;
    private readonly UserManager<ApplicationUser> _users;
    private readonly TimeProvider _clock;

    public AssetsController(AppDbContext db, AssetService assets, UserManager<ApplicationUser> users, TimeProvider clock)
    {
        _db = db;
        _assets = assets;
        _users = users;
        _clock = clock;
    }

    public async Task<IActionResult> Index(string? search, int? categoryId, AssetStatus? status, string? warranty,
        string sort = "tag", int page = 1)
    {
        var query = Filter(search, categoryId, status, warranty);

        query = sort switch
        {
            "name" => query.OrderBy(a => a.Name).ThenBy(a => a.AssetTag),
            "status" => query.OrderBy(a => a.Status).ThenBy(a => a.AssetTag),
            "warranty" => query.OrderBy(a => a.WarrantyExpiry == null).ThenBy(a => a.WarrantyExpiry),
            "purchased" => query.OrderByDescending(a => a.PurchaseDate),
            "updated" => query.OrderByDescending(a => a.UpdatedAt),
            _ => query.OrderBy(a => a.AssetTag),
        };

        var vm = new AssetListViewModel
        {
            Assets = await PagedList<Asset>.CreateAsync(query, page, PageSize),
            Search = search, CategoryId = categoryId, Status = status, Warranty = warranty, Sort = sort,
            Categories = await CategoryListAsync(categoryId),
        };
        return View(vm);
    }

    public async Task<IActionResult> Export(string? search, int? categoryId, AssetStatus? status, string? warranty)
    {
        var rows = await Filter(search, categoryId, status, warranty).OrderBy(a => a.AssetTag).ToListAsync();
        var csv = Csv.Build(
            new[] { "Asset tag", "Name", "Category", "Brand", "Model", "Serial number", "Status", "Assigned to", "Department",
                    "Location", "Purchase date", "Purchase cost (MVR)", "Supplier", "Warranty expiry" },
            rows.Select(a => new object?[]
            {
                a.AssetTag, a.Name, a.Category?.Name, a.Brand, a.Model, a.SerialNumber, a.Status,
                a.AssignedEmployee?.FullName, a.AssignedEmployee?.Department?.Name, a.Location,
                a.PurchaseDate, a.PurchaseCost, a.Supplier, a.WarrantyExpiry,
            }));
        return File(csv, "text/csv", $"assets-{_clock.GetLocalNow():yyyyMMdd}.csv");
    }

    private IQueryable<Asset> Filter(string? search, int? categoryId, AssetStatus? status, string? warranty)
    {
        var today = _clock.GetLocalNow().Date;
        var query = _db.Assets.AsNoTracking()
            .Include(a => a.Category)
            .Include(a => a.AssignedEmployee).ThenInclude(e => e!.Department)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim();
            query = query.Where(a => a.AssetTag.Contains(s) || a.Name.Contains(s) || (a.SerialNumber != null && a.SerialNumber.Contains(s))
                                     || (a.Brand != null && a.Brand.Contains(s)) || (a.Model != null && a.Model.Contains(s))
                                     || (a.Location != null && a.Location.Contains(s))
                                     || (a.AssignedEmployee != null && a.AssignedEmployee.FullName.Contains(s)));
        }
        if (categoryId.HasValue) query = query.Where(a => a.CategoryId == categoryId);
        if (status.HasValue) query = query.Where(a => a.Status == status);
        query = warranty switch
        {
            "expiring" => query.Where(a => a.WarrantyExpiry >= today && a.WarrantyExpiry <= today.AddDays(60)),
            "expired" => query.Where(a => a.WarrantyExpiry < today),
            "active" => query.Where(a => a.WarrantyExpiry >= today),
            _ => query,
        };
        return query;
    }

    public async Task<IActionResult> Details(int id)
    {
        var asset = await _db.Assets.AsNoTracking()
            .Include(a => a.Category)
            .Include(a => a.AssignedEmployee).ThenInclude(e => e!.Department)
            .Include(a => a.Assignments.OrderByDescending(x => x.AssignedAt)).ThenInclude(x => x.Employee)
            .Include(a => a.MaintenanceRecords.OrderByDescending(m => m.PerformedOn))
            .Include(a => a.Tickets.OrderByDescending(t => t.CreatedAt))
            .AsSplitQuery()
            .FirstOrDefaultAsync(a => a.Id == id);
        return asset is null ? NotFound() : View(asset);
    }

    [HttpGet]
    public async Task<IActionResult> Create() =>
        View("Form", new AssetFormViewModel
        {
            PurchaseDate = _clock.GetLocalNow().Date,
            Categories = await CategoryListAsync(null),
        });

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(AssetFormViewModel form)
    {
        await ValidateUniqueAsync(form);
        if (!ModelState.IsValid)
        {
            form.Categories = await CategoryListAsync(form.CategoryId);
            return View("Form", form);
        }

        var asset = new Asset
        {
            AssetTag = string.IsNullOrWhiteSpace(form.AssetTag) ? await _assets.NextAssetTagAsync() : form.AssetTag.Trim().ToUpperInvariant(),
            Status = AssetStatus.InStock,
            CreatedAt = _clock.GetUtcNow().UtcDateTime,
        };
        Map(form, asset);
        _db.Assets.Add(asset);
        await _db.SaveChangesAsync();
        TempData["Success"] = $"Asset {asset.AssetTag} created.";
        return RedirectToAction(nameof(Details), new { id = asset.Id });
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var a = await _db.Assets.FindAsync(id);
        if (a is null) return NotFound();
        return View("Form", new AssetFormViewModel
        {
            Id = a.Id, AssetTag = a.AssetTag, Name = a.Name, CategoryId = a.CategoryId, Brand = a.Brand, Model = a.Model,
            SerialNumber = a.SerialNumber, Location = a.Location, PurchaseDate = a.PurchaseDate, PurchaseCost = a.PurchaseCost,
            Supplier = a.Supplier, WarrantyExpiry = a.WarrantyExpiry, Notes = a.Notes,
            Categories = await CategoryListAsync(a.CategoryId),
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, AssetFormViewModel form)
    {
        if (id != form.Id) return BadRequest();
        var asset = await _db.Assets.FindAsync(id);
        if (asset is null) return NotFound();

        if (string.IsNullOrWhiteSpace(form.AssetTag))
            ModelState.AddModelError(nameof(form.AssetTag), "The asset tag is required.");
        await ValidateUniqueAsync(form);
        if (!ModelState.IsValid)
        {
            form.Categories = await CategoryListAsync(form.CategoryId);
            return View("Form", form);
        }

        asset.AssetTag = form.AssetTag!.Trim().ToUpperInvariant();
        Map(form, asset);
        await _db.SaveChangesAsync();
        TempData["Success"] = $"Asset {asset.AssetTag} updated.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpGet]
    public async Task<IActionResult> Assign(int id)
    {
        var asset = await _db.Assets.FindAsync(id);
        if (asset is null) return NotFound();
        if (asset.Status == AssetStatus.Retired)
        {
            TempData["Error"] = "Retired assets cannot be assigned.";
            return RedirectToAction(nameof(Details), new { id });
        }
        return View(new AssignAssetViewModel
        {
            AssetId = asset.Id, AssetTag = asset.AssetTag, AssetName = asset.Name,
            EmployeeId = asset.AssignedEmployeeId, Employees = await EmployeeListAsync(asset.AssignedEmployeeId),
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Assign(AssignAssetViewModel model)
    {
        var asset = await _db.Assets.FindAsync(model.AssetId);
        if (asset is null) return NotFound();
        if (!ModelState.IsValid)
        {
            model.AssetTag = asset.AssetTag; model.AssetName = asset.Name;
            model.Employees = await EmployeeListAsync(model.EmployeeId);
            return View(model);
        }

        var employee = await _db.Employees.FindAsync(model.EmployeeId);
        if (employee is null || !employee.IsActive) return BadRequest();

        try
        {
            await _assets.AssignAsync(asset, employee.Id, model.Notes, await CurrentUserNameAsync());
            TempData["Success"] = $"{asset.AssetTag} assigned to {employee.FullName}.";
        }
        catch (InvalidOperationException ex)
        {
            TempData["Error"] = ex.Message;
        }
        return RedirectToAction(nameof(Details), new { id = asset.Id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Return(int id, string? notes)
    {
        var asset = await _db.Assets.FindAsync(id);
        if (asset is null) return NotFound();
        await _assets.ReturnAsync(asset, notes, await CurrentUserNameAsync());
        TempData["Success"] = $"{asset.AssetTag} returned to stock.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SetStatus(int id, AssetStatus status)
    {
        var asset = await _db.Assets.FindAsync(id);
        if (asset is null) return NotFound();
        if (status == AssetStatus.Assigned) return RedirectToAction(nameof(Assign), new { id });

        if (asset.AssignedEmployeeId.HasValue)
            await _assets.ReturnAsync(asset, $"Marked as {status.DisplayName().ToLowerInvariant()}", await CurrentUserNameAsync(), status);
        else
        {
            asset.Status = status;
            asset.UpdatedAt = _clock.GetUtcNow().UtcDateTime;
            await _db.SaveChangesAsync();
        }
        TempData["Success"] = $"{asset.AssetTag} marked as {status.DisplayName().ToLowerInvariant()}.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var asset = await _db.Assets.Include(a => a.Tickets).FirstOrDefaultAsync(a => a.Id == id);
        if (asset is null) return NotFound();
        if (asset.Tickets.Count > 0)
        {
            TempData["Error"] = "This asset is linked to support tickets. Mark it as retired instead of deleting it.";
            return RedirectToAction(nameof(Details), new { id });
        }
        _db.Assets.Remove(asset);
        await _db.SaveChangesAsync();
        TempData["Success"] = $"Asset {asset.AssetTag} deleted.";
        return RedirectToAction(nameof(Index));
    }

    // ------------------------------------------------------------------ helpers

    private static void Map(AssetFormViewModel m, Asset a)
    {
        a.Name = m.Name.Trim();
        a.CategoryId = m.CategoryId!.Value;
        a.Brand = m.Brand?.Trim();
        a.Model = m.Model?.Trim();
        a.SerialNumber = string.IsNullOrWhiteSpace(m.SerialNumber) ? null : m.SerialNumber.Trim();
        a.Location = m.Location?.Trim();
        a.PurchaseDate = m.PurchaseDate;
        a.PurchaseCost = m.PurchaseCost;
        a.Supplier = m.Supplier?.Trim();
        a.WarrantyExpiry = m.WarrantyExpiry;
        a.Notes = m.Notes?.Trim();
        a.UpdatedAt = DateTime.UtcNow;
    }

    private async Task ValidateUniqueAsync(AssetFormViewModel m)
    {
        if (!string.IsNullOrWhiteSpace(m.AssetTag))
        {
            var tag = m.AssetTag.Trim().ToUpperInvariant();
            if (await _db.Assets.AnyAsync(a => a.AssetTag == tag && a.Id != m.Id))
                ModelState.AddModelError(nameof(m.AssetTag), "Another asset already uses this tag.");
        }
        if (!string.IsNullOrWhiteSpace(m.SerialNumber))
        {
            var sn = m.SerialNumber.Trim();
            if (await _db.Assets.AnyAsync(a => a.SerialNumber == sn && a.Id != m.Id))
                ModelState.AddModelError(nameof(m.SerialNumber), "Another asset already has this serial number.");
        }
        if (m.WarrantyExpiry.HasValue && m.PurchaseDate.HasValue && m.WarrantyExpiry < m.PurchaseDate)
            ModelState.AddModelError(nameof(m.WarrantyExpiry), "Warranty expiry cannot be before the purchase date.");
    }

    private async Task<IEnumerable<SelectListItem>> CategoryListAsync(int? selected) =>
        await _db.AssetCategories.OrderBy(c => c.Name)
            .Select(c => new SelectListItem(c.Name, c.Id.ToString(), c.Id == selected)).ToListAsync();

    private async Task<IEnumerable<SelectListItem>> EmployeeListAsync(int? selected) =>
        await _db.Employees.Where(e => e.IsActive).OrderBy(e => e.FullName)
            .Select(e => new SelectListItem(e.FullName + " (" + e.Department!.Name + ")", e.Id.ToString(), e.Id == selected))
            .ToListAsync();

    private async Task<string> CurrentUserNameAsync() => (await _users.GetUserAsync(User))?.FullName ?? User.Identity?.Name ?? "system";
}
