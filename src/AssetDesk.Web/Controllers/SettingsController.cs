using AssetDesk.Web.Data;
using AssetDesk.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AssetDesk.Web.Controllers;

/// <summary>Lookup lists: departments and asset categories.</summary>
[Authorize(Roles = Roles.Admin)]
public class SettingsController : Controller
{
    private readonly AppDbContext _db;

    public SettingsController(AppDbContext db) => _db = db;

    public async Task<IActionResult> Index()
    {
        ViewBag.Departments = await _db.Departments.AsNoTracking().OrderBy(d => d.Name)
            .Select(d => new LookupRow(d.Id, d.Name, d.Code, d.Employees.Count(e => e.IsActive))).ToListAsync();
        ViewBag.Categories = await _db.AssetCategories.AsNoTracking().OrderBy(c => c.Name)
            .Select(c => new LookupRow(c.Id, c.Name, c.Description, c.Assets.Count)).ToListAsync();
        return View();
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveDepartment(int id, string name, string? code)
    {
        name = (name ?? string.Empty).Trim();
        if (name.Length is 0 or > 100) return Fail("Department name is required (max 100 characters).");
        if (await _db.Departments.AnyAsync(d => d.Name == name && d.Id != id)) return Fail("A department with this name already exists.");

        var dep = id == 0 ? new Department() : await _db.Departments.FindAsync(id);
        if (dep is null) return NotFound();
        dep.Name = name;
        dep.Code = string.IsNullOrWhiteSpace(code) ? null : code.Trim().ToUpperInvariant()[..Math.Min(code.Trim().Length, 20)];
        if (id == 0) _db.Departments.Add(dep);
        await _db.SaveChangesAsync();
        TempData["Success"] = $"Department '{dep.Name}' saved.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteDepartment(int id)
    {
        var dep = await _db.Departments.FindAsync(id);
        if (dep is null) return NotFound();
        if (await _db.Employees.AnyAsync(e => e.DepartmentId == id))
            return Fail($"'{dep.Name}' still has employees. Move them to another department first.");
        _db.Departments.Remove(dep);
        await _db.SaveChangesAsync();
        TempData["Success"] = $"Department '{dep.Name}' deleted.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveCategory(int id, string name, string? description)
    {
        name = (name ?? string.Empty).Trim();
        if (name.Length is 0 or > 60) return Fail("Category name is required (max 60 characters).");
        if (await _db.AssetCategories.AnyAsync(c => c.Name == name && c.Id != id)) return Fail("A category with this name already exists.");

        var cat = id == 0 ? new AssetCategory() : await _db.AssetCategories.FindAsync(id);
        if (cat is null) return NotFound();
        cat.Name = name;
        cat.Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        if (id == 0) _db.AssetCategories.Add(cat);
        await _db.SaveChangesAsync();
        TempData["Success"] = $"Category '{cat.Name}' saved.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteCategory(int id)
    {
        var cat = await _db.AssetCategories.FindAsync(id);
        if (cat is null) return NotFound();
        if (await _db.Assets.AnyAsync(a => a.CategoryId == id))
            return Fail($"'{cat.Name}' is used by assets and cannot be deleted.");
        _db.AssetCategories.Remove(cat);
        await _db.SaveChangesAsync();
        TempData["Success"] = $"Category '{cat.Name}' deleted.";
        return RedirectToAction(nameof(Index));
    }

    private IActionResult Fail(string message)
    {
        TempData["Error"] = message;
        return RedirectToAction(nameof(Index));
    }
}

public record LookupRow(int Id, string Name, string? Extra, int Count);
