using AssetDesk.Web.Models;
using AssetDesk.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AssetDesk.Web.Controllers;

[Authorize(Roles = Roles.Admin)]
public class UsersController : Controller
{
    private readonly UserManager<ApplicationUser> _users;

    public UsersController(UserManager<ApplicationUser> users) => _users = users;

    public async Task<IActionResult> Index()
    {
        var users = await _users.Users.AsNoTracking().OrderBy(u => u.FullName).ToListAsync();
        var list = new List<UserListItem>();
        foreach (var u in users)
        {
            var roles = await _users.GetRolesAsync(u);
            list.Add(new UserListItem
            {
                Id = u.Id, FullName = u.FullName, Email = u.Email ?? string.Empty,
                Role = roles.FirstOrDefault() ?? "-", IsActive = u.IsActive, CreatedAt = u.CreatedAt,
            });
        }
        return View(list);
    }

    [HttpGet]
    public IActionResult Create() => View("Form", new UserFormViewModel());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(UserFormViewModel model)
    {
        if (string.IsNullOrWhiteSpace(model.Password))
            ModelState.AddModelError(nameof(model.Password), "Set an initial password.");
        if (!Roles.All.Contains(model.Role))
            ModelState.AddModelError(nameof(model.Role), "Choose a valid role.");
        if (!ModelState.IsValid) return View("Form", model);

        var user = new ApplicationUser
        {
            UserName = model.Email.Trim(), Email = model.Email.Trim(), FullName = model.FullName.Trim(),
            IsActive = model.IsActive, EmailConfirmed = true,
        };
        var result = await _users.CreateAsync(user, model.Password!);
        if (!result.Succeeded)
        {
            foreach (var e in result.Errors) ModelState.AddModelError(string.Empty, e.Description);
            return View("Form", model);
        }
        await _users.AddToRoleAsync(user, model.Role);
        TempData["Success"] = $"User {user.Email} created.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(string id)
    {
        var user = await _users.FindByIdAsync(id);
        if (user is null) return NotFound();
        var roles = await _users.GetRolesAsync(user);
        return View("Form", new UserFormViewModel
        {
            Id = user.Id, FullName = user.FullName, Email = user.Email ?? string.Empty,
            Role = roles.FirstOrDefault() ?? Roles.Staff, IsActive = user.IsActive,
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(string id, UserFormViewModel model)
    {
        if (id != model.Id) return BadRequest();
        var user = await _users.FindByIdAsync(id);
        if (user is null) return NotFound();

        var isSelf = user.Id == _users.GetUserId(User);
        if (isSelf && (!model.IsActive || model.Role != Roles.Admin))
            ModelState.AddModelError(string.Empty, "You cannot remove your own administrator access or deactivate yourself.");
        if (!Roles.All.Contains(model.Role))
            ModelState.AddModelError(nameof(model.Role), "Choose a valid role.");
        if (!ModelState.IsValid) return View("Form", model);

        user.FullName = model.FullName.Trim();
        user.Email = model.Email.Trim();
        user.UserName = model.Email.Trim();
        user.IsActive = model.IsActive;
        var update = await _users.UpdateAsync(user);
        if (!update.Succeeded)
        {
            foreach (var e in update.Errors) ModelState.AddModelError(string.Empty, e.Description);
            return View("Form", model);
        }

        var current = await _users.GetRolesAsync(user);
        if (!current.SequenceEqual(new[] { model.Role }))
        {
            await _users.RemoveFromRolesAsync(user, current);
            await _users.AddToRoleAsync(user, model.Role);
        }

        if (!string.IsNullOrWhiteSpace(model.Password))
        {
            var token = await _users.GeneratePasswordResetTokenAsync(user);
            var reset = await _users.ResetPasswordAsync(user, token, model.Password);
            if (!reset.Succeeded)
            {
                foreach (var e in reset.Errors) ModelState.AddModelError(nameof(model.Password), e.Description);
                return View("Form", model);
            }
        }

        // Sign the user out of other sessions when their access changes.
        if (!isSelf) await _users.UpdateSecurityStampAsync(user);
        TempData["Success"] = $"User {user.Email} updated.";
        return RedirectToAction(nameof(Index));
    }
}
