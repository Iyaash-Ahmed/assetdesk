using AssetDesk.Web.Data;
using AssetDesk.Web.Infrastructure;
using AssetDesk.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace AssetDesk.Web.Controllers;

[Authorize(Roles = Roles.ItTeam)]
public class EmployeesController : Controller
{
    private const int PageSize = 15;
    private readonly AppDbContext _db;

    public EmployeesController(AppDbContext db) => _db = db;

    public async Task<IActionResult> Index(string? search, int? departmentId, bool showInactive = false, int page = 1)
    {
        var query = _db.Employees.AsNoTracking().Include(e => e.Department).AsQueryable();
        if (!showInactive) query = query.Where(e => e.IsActive);
        if (departmentId.HasValue) query = query.Where(e => e.DepartmentId == departmentId);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim();
            query = query.Where(e => e.FullName.Contains(s) || (e.StaffNumber != null && e.StaffNumber.Contains(s))
                                     || (e.Email != null && e.Email.Contains(s)) || (e.Designation != null && e.Designation.Contains(s)));
        }

        var paged = await PagedList<Employee>.CreateAsync(query.OrderBy(e => e.FullName), page, PageSize);
        var ids = paged.Items.Select(e => e.Id).ToList();
        ViewBag.AssetCounts = await _db.Assets.Where(a => a.AssignedEmployeeId != null && ids.Contains(a.AssignedEmployeeId.Value))
            .GroupBy(a => a.AssignedEmployeeId!.Value).Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count);
        ViewBag.Search = search;
        ViewBag.DepartmentId = departmentId;
        ViewBag.ShowInactive = showInactive;
        ViewBag.Departments = await DepartmentListAsync(departmentId);
        return View(paged);
    }

    public async Task<IActionResult> Details(int id)
    {
        var employee = await _db.Employees.AsNoTracking().Include(e => e.Department)
            .Include(e => e.Assets).ThenInclude(a => a.Category)
            .FirstOrDefaultAsync(e => e.Id == id);
        if (employee is null) return NotFound();

        ViewBag.History = await _db.AssetAssignments.AsNoTracking().Include(x => x.Asset)
            .Where(x => x.EmployeeId == id).OrderByDescending(x => x.AssignedAt).ToListAsync();
        ViewBag.Tickets = await _db.Tickets.AsNoTracking().Include(t => t.AssignedTo)
            .Where(t => t.EmployeeId == id).OrderByDescending(t => t.CreatedAt).Take(10).ToListAsync();
        return View(employee);
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        ViewBag.Departments = await DepartmentListAsync(null);
        return View("Form", new Employee());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([Bind("FullName,StaffNumber,Designation,Email,Phone,DepartmentId,IsActive")] Employee employee)
    {
        await ValidateAsync(employee);
        if (!ModelState.IsValid)
        {
            ViewBag.Departments = await DepartmentListAsync(employee.DepartmentId);
            return View("Form", employee);
        }
        Normalise(employee);
        _db.Employees.Add(employee);
        await _db.SaveChangesAsync();
        TempData["Success"] = $"{employee.FullName} added.";
        return RedirectToAction(nameof(Details), new { id = employee.Id });
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var employee = await _db.Employees.FindAsync(id);
        if (employee is null) return NotFound();
        ViewBag.Departments = await DepartmentListAsync(employee.DepartmentId);
        return View("Form", employee);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, [Bind("Id,FullName,StaffNumber,Designation,Email,Phone,DepartmentId,IsActive")] Employee input)
    {
        if (id != input.Id) return BadRequest();
        var employee = await _db.Employees.FindAsync(id);
        if (employee is null) return NotFound();

        await ValidateAsync(input);
        if (!input.IsActive && await _db.Assets.AnyAsync(a => a.AssignedEmployeeId == id))
            ModelState.AddModelError(nameof(input.IsActive), "Return this employee's assets before marking them inactive.");
        if (!ModelState.IsValid)
        {
            ViewBag.Departments = await DepartmentListAsync(input.DepartmentId);
            return View("Form", input);
        }

        Normalise(input);
        employee.FullName = input.FullName;
        employee.StaffNumber = input.StaffNumber;
        employee.Designation = input.Designation;
        employee.Email = input.Email;
        employee.Phone = input.Phone;
        employee.DepartmentId = input.DepartmentId;
        employee.IsActive = input.IsActive;
        await _db.SaveChangesAsync();
        TempData["Success"] = $"{employee.FullName} updated.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var employee = await _db.Employees.FindAsync(id);
        if (employee is null) return NotFound();

        var inUse = await _db.Assets.AnyAsync(a => a.AssignedEmployeeId == id)
                    || await _db.AssetAssignments.AnyAsync(x => x.EmployeeId == id)
                    || await _db.Tickets.AnyAsync(t => t.EmployeeId == id);
        if (inUse)
        {
            TempData["Error"] = "This employee has asset or ticket history, so the record is kept. Mark them inactive instead.";
            return RedirectToAction(nameof(Details), new { id });
        }
        _db.Employees.Remove(employee);
        await _db.SaveChangesAsync();
        TempData["Success"] = $"{employee.FullName} deleted.";
        return RedirectToAction(nameof(Index));
    }

    private async Task ValidateAsync(Employee e)
    {
        if (!await _db.Departments.AnyAsync(d => d.Id == e.DepartmentId))
            ModelState.AddModelError(nameof(e.DepartmentId), "Choose a department.");
        if (!string.IsNullOrWhiteSpace(e.StaffNumber))
        {
            var no = e.StaffNumber.Trim().ToUpperInvariant();
            if (await _db.Employees.AnyAsync(x => x.StaffNumber == no && x.Id != e.Id))
                ModelState.AddModelError(nameof(e.StaffNumber), "Another employee already has this staff ID.");
        }
        ModelState.Remove(nameof(Employee.Department));
    }

    private static void Normalise(Employee e)
    {
        e.FullName = e.FullName.Trim();
        e.StaffNumber = string.IsNullOrWhiteSpace(e.StaffNumber) ? null : e.StaffNumber.Trim().ToUpperInvariant();
        e.Email = string.IsNullOrWhiteSpace(e.Email) ? null : e.Email.Trim().ToLowerInvariant();
        e.Designation = e.Designation?.Trim();
        e.Phone = e.Phone?.Trim();
    }

    private async Task<IEnumerable<SelectListItem>> DepartmentListAsync(int? selected) =>
        await _db.Departments.OrderBy(d => d.Name)
            .Select(d => new SelectListItem(d.Name, d.Id.ToString(), d.Id == selected)).ToListAsync();
}
