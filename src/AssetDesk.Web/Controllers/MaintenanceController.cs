using AssetDesk.Web.Data;
using AssetDesk.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace AssetDesk.Web.Controllers;

[Authorize(Roles = Roles.ItTeam)]
public class MaintenanceController : Controller
{
    private readonly AppDbContext _db;
    private readonly UserManager<ApplicationUser> _users;

    public MaintenanceController(AppDbContext db, UserManager<ApplicationUser> users)
    {
        _db = db;
        _users = users;
    }

    [HttpGet]
    public async Task<IActionResult> Create(int assetId)
    {
        var asset = await _db.Assets.FindAsync(assetId);
        if (asset is null) return NotFound();
        ViewBag.Asset = asset;
        var user = await _users.GetUserAsync(User);
        return View(new MaintenanceRecord { AssetId = assetId, PerformedOn = DateTime.Today, PerformedBy = user?.FullName });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(
        [Bind(nameof(MaintenanceRecord.AssetId), nameof(MaintenanceRecord.PerformedOn), nameof(MaintenanceRecord.Type),
              nameof(MaintenanceRecord.Description), nameof(MaintenanceRecord.Cost), nameof(MaintenanceRecord.PerformedBy))]
        MaintenanceRecord record)
    {
        var asset = await _db.Assets.FindAsync(record.AssetId);
        if (asset is null) return NotFound();
        ModelState.Remove(nameof(MaintenanceRecord.Asset));
        if (record.PerformedOn.Date > DateTime.Today)
            ModelState.AddModelError(nameof(record.PerformedOn), "The date cannot be in the future.");
        if (!ModelState.IsValid)
        {
            ViewBag.Asset = asset;
            return View(record);
        }

        _db.MaintenanceRecords.Add(record);
        asset.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        TempData["Success"] = "Maintenance record added.";
        return RedirectToAction("Details", "Assets", new { id = record.AssetId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var record = await _db.MaintenanceRecords.FindAsync(id);
        if (record is null) return NotFound();
        _db.MaintenanceRecords.Remove(record);
        await _db.SaveChangesAsync();
        TempData["Success"] = "Maintenance record removed.";
        return RedirectToAction("Details", "Assets", new { id = record.AssetId });
    }
}
