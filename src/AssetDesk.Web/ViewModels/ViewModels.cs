using System.ComponentModel.DataAnnotations;
using AssetDesk.Web.Infrastructure;
using AssetDesk.Web.Models;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace AssetDesk.Web.ViewModels;

public record LabelCount(string Label, int Count);

public class DashboardViewModel
{
    public int TotalAssets { get; set; }
    public decimal ActiveAssetValue { get; set; }
    public Dictionary<AssetStatus, int> AssetsByStatus { get; set; } = new();
    public List<LabelCount> AssetsByCategory { get; set; } = new();
    public Dictionary<TicketStatus, int> TicketsByStatus { get; set; } = new();
    public int OpenTickets { get; set; }
    public int UrgentOpenTickets { get; set; }
    public int UnassignedTickets { get; set; }
    public int ResolvedLast30Days { get; set; }
    public double? AverageResolutionHours { get; set; }
    public List<Asset> ExpiringWarranties { get; set; } = new();
    public List<Ticket> RecentTickets { get; set; } = new();
    public List<LabelCount> TicketsPerWeek { get; set; } = new();
}

public class AssetListViewModel
{
    public PagedList<Asset> Assets { get; set; } = default!;
    public string? Search { get; set; }
    public int? CategoryId { get; set; }
    public AssetStatus? Status { get; set; }
    public string? Warranty { get; set; }
    public string Sort { get; set; } = "tag";
    public IEnumerable<SelectListItem> Categories { get; set; } = Enumerable.Empty<SelectListItem>();
}

public class AssetFormViewModel
{
    public int Id { get; set; }

    [StringLength(20)]
    [Display(Name = "Asset tag", Prompt = "Leave blank to generate")]
    public string? AssetTag { get; set; }

    [Required, StringLength(120)]
    [Display(Name = "Name", Prompt = "e.g. Desktop PC")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Choose a category.")]
    [Display(Name = "Category")]
    public int? CategoryId { get; set; }

    [StringLength(60)] public string? Brand { get; set; }
    [StringLength(80)] public string? Model { get; set; }

    [StringLength(80)]
    [Display(Name = "Serial number")]
    public string? SerialNumber { get; set; }

    [StringLength(100)] public string? Location { get; set; }

    [DataType(DataType.Date)]
    [Display(Name = "Purchase date")]
    public DateTime? PurchaseDate { get; set; }

    [Range(0, 10_000_000)]
    [Display(Name = "Purchase cost (MVR)")]
    public decimal? PurchaseCost { get; set; }

    [StringLength(100)] public string? Supplier { get; set; }

    [DataType(DataType.Date)]
    [Display(Name = "Warranty expiry")]
    public DateTime? WarrantyExpiry { get; set; }

    [StringLength(1000), DataType(DataType.MultilineText)]
    public string? Notes { get; set; }

    public IEnumerable<SelectListItem> Categories { get; set; } = Enumerable.Empty<SelectListItem>();
}

public class AssignAssetViewModel
{
    public int AssetId { get; set; }
    public string AssetTag { get; set; } = string.Empty;
    public string AssetName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Choose an employee.")]
    [Display(Name = "Employee")]
    public int? EmployeeId { get; set; }

    [StringLength(300)]
    public string? Notes { get; set; }

    public IEnumerable<SelectListItem> Employees { get; set; } = Enumerable.Empty<SelectListItem>();
}

public class TicketListViewModel
{
    public PagedList<Ticket> Tickets { get; set; } = default!;
    public string? Search { get; set; }
    public TicketStatus? Status { get; set; }
    public TicketPriority? Priority { get; set; }
    public TicketCategory? Category { get; set; }
    public string View { get; set; } = "open";
    public bool IsItTeam { get; set; }
}

public class TicketFormViewModel
{
    public int Id { get; set; }

    [Required, StringLength(150)]
    [Display(Name = "Title", Prompt = "Short summary of the problem")]
    public string Title { get; set; } = string.Empty;

    [Required, StringLength(4000)]
    [DataType(DataType.MultilineText)]
    [Display(Prompt = "What happened, when it started and any error messages")]
    public string Description { get; set; } = string.Empty;

    public TicketCategory Category { get; set; } = TicketCategory.Hardware;
    public TicketPriority Priority { get; set; } = TicketPriority.Medium;

    [Display(Name = "Related asset")]
    public int? AssetId { get; set; }

    [Display(Name = "Requested for")]
    public int? EmployeeId { get; set; }

    [Display(Name = "Assign to")]
    public string? AssignedToId { get; set; }

    public IEnumerable<SelectListItem> Assets { get; set; } = Enumerable.Empty<SelectListItem>();
    public IEnumerable<SelectListItem> Employees { get; set; } = Enumerable.Empty<SelectListItem>();
    public IEnumerable<SelectListItem> Technicians { get; set; } = Enumerable.Empty<SelectListItem>();
    public bool IsItTeam { get; set; }
}

public class TicketDetailsViewModel
{
    public Ticket Ticket { get; set; } = default!;
    public bool IsItTeam { get; set; }
    public IEnumerable<SelectListItem> Technicians { get; set; } = Enumerable.Empty<SelectListItem>();

    [Required, StringLength(2000)]
    [Display(Name = "Add an update")]
    public string? NewComment { get; set; }
}

public class ReportsViewModel
{
    public List<CategorySummary> Categories { get; set; } = new();
    public List<DepartmentSummary> Departments { get; set; } = new();
    public List<TechnicianSummary> Technicians { get; set; } = new();
    public List<Asset> WarrantyExpired { get; set; } = new();
    public decimal MaintenanceCostThisYear { get; set; }
}

public record CategorySummary(string Category, int Total, int InUse, int InStock, int InRepair, int Retired, decimal Value);
public record DepartmentSummary(string Department, int Employees, int Assets, decimal Value);
public record TechnicianSummary(string Technician, int Open, int ResolvedLast30, double? AvgHours);

public class UserListItem
{
    public string Id { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class UserFormViewModel
{
    public string? Id { get; set; }

    [Required, StringLength(100)]
    [Display(Name = "Full name")]
    public string FullName { get; set; } = string.Empty;

    [Required, EmailAddress, StringLength(150)]
    public string Email { get; set; } = string.Empty;

    [Required]
    public string Role { get; set; } = Roles.Staff;

    [DataType(DataType.Password), StringLength(100, MinimumLength = 8)]
    [Display(Name = "Password", Prompt = "At least 8 characters")]
    public string? Password { get; set; }

    [Display(Name = "Active")]
    public bool IsActive { get; set; } = true;
}

public class LoginViewModel
{
    [Required, EmailAddress]
    public string Email { get; set; } = string.Empty;

    [Required, DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    [Display(Name = "Keep me signed in")]
    public bool RememberMe { get; set; }

    public string? ReturnUrl { get; set; }
}

public class ChangePasswordViewModel
{
    [Required, DataType(DataType.Password)]
    [Display(Name = "Current password")]
    public string CurrentPassword { get; set; } = string.Empty;

    [Required, DataType(DataType.Password), StringLength(100, MinimumLength = 8)]
    [Display(Name = "New password")]
    public string NewPassword { get; set; } = string.Empty;

    [Required, DataType(DataType.Password), Compare(nameof(NewPassword), ErrorMessage = "The passwords do not match.")]
    [Display(Name = "Confirm new password")]
    public string ConfirmPassword { get; set; } = string.Empty;
}
