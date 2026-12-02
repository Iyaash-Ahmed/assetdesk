using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace AssetDesk.Web.Models;

public class ApplicationUser : IdentityUser
{
    [Required, StringLength(100)]
    [Display(Name = "Full name")]
    public string FullName { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class Department
{
    public int Id { get; set; }

    [Required, StringLength(100)]
    public string Name { get; set; } = string.Empty;

    [StringLength(20)]
    public string? Code { get; set; }

    public ICollection<Employee> Employees { get; set; } = new List<Employee>();
}

public class AssetCategory
{
    public int Id { get; set; }

    [Required, StringLength(60)]
    public string Name { get; set; } = string.Empty;

    [StringLength(200)]
    public string? Description { get; set; }

    public ICollection<Asset> Assets { get; set; } = new List<Asset>();
}

public class Employee
{
    public int Id { get; set; }

    [Required, StringLength(100)]
    [Display(Name = "Full name")]
    public string FullName { get; set; } = string.Empty;

    [StringLength(20)]
    [Display(Name = "Staff ID")]
    public string? StaffNumber { get; set; }

    [StringLength(80)]
    public string? Designation { get; set; }

    [EmailAddress, StringLength(150)]
    public string? Email { get; set; }

    [Phone, StringLength(30)]
    public string? Phone { get; set; }

    [Display(Name = "Department")]
    public int DepartmentId { get; set; }
    public Department? Department { get; set; }

    public bool IsActive { get; set; } = true;

    public ICollection<Asset> Assets { get; set; } = new List<Asset>();
}

public class Asset
{
    public int Id { get; set; }

    [Required, StringLength(20)]
    [Display(Name = "Asset tag")]
    public string AssetTag { get; set; } = string.Empty;

    [Required, StringLength(120)]
    public string Name { get; set; } = string.Empty;

    [Display(Name = "Category")]
    public int CategoryId { get; set; }
    public AssetCategory? Category { get; set; }

    [StringLength(60)]
    public string? Brand { get; set; }

    [StringLength(80)]
    public string? Model { get; set; }

    [StringLength(80)]
    [Display(Name = "Serial number")]
    public string? SerialNumber { get; set; }

    public AssetStatus Status { get; set; } = AssetStatus.InStock;

    [StringLength(100)]
    public string? Location { get; set; }

    [DataType(DataType.Date)]
    [Display(Name = "Purchase date")]
    public DateTime? PurchaseDate { get; set; }

    [Range(0, 10_000_000)]
    [Display(Name = "Purchase cost (MVR)")]
    public decimal? PurchaseCost { get; set; }

    [StringLength(100)]
    public string? Supplier { get; set; }

    [DataType(DataType.Date)]
    [Display(Name = "Warranty expiry")]
    public DateTime? WarrantyExpiry { get; set; }

    [Display(Name = "Assigned to")]
    public int? AssignedEmployeeId { get; set; }
    public Employee? AssignedEmployee { get; set; }

    [StringLength(1000), DataType(DataType.MultilineText)]
    public string? Notes { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<AssetAssignment> Assignments { get; set; } = new List<AssetAssignment>();
    public ICollection<MaintenanceRecord> MaintenanceRecords { get; set; } = new List<MaintenanceRecord>();
    public ICollection<Ticket> Tickets { get; set; } = new List<Ticket>();

    public bool WarrantyExpiresWithin(int days, DateTime today) =>
        WarrantyExpiry.HasValue && WarrantyExpiry.Value.Date >= today.Date && WarrantyExpiry.Value.Date <= today.Date.AddDays(days);

    public bool IsUnderWarranty(DateTime today) => WarrantyExpiry.HasValue && WarrantyExpiry.Value.Date >= today.Date;
}

/// <summary>Check-out / check-in history of an asset.</summary>
public class AssetAssignment
{
    public int Id { get; set; }

    public int AssetId { get; set; }
    public Asset? Asset { get; set; }

    public int EmployeeId { get; set; }
    public Employee? Employee { get; set; }

    public DateTime AssignedAt { get; set; }
    public DateTime? ReturnedAt { get; set; }

    [StringLength(300)]
    public string? Notes { get; set; }

    [StringLength(100)]
    public string? RecordedBy { get; set; }
}

public class MaintenanceRecord
{
    public int Id { get; set; }

    public int AssetId { get; set; }
    public Asset? Asset { get; set; }

    [DataType(DataType.Date)]
    [Display(Name = "Date")]
    public DateTime PerformedOn { get; set; } = DateTime.Today;

    public MaintenanceType Type { get; set; }

    [Required, StringLength(500)]
    public string Description { get; set; } = string.Empty;

    [Range(0, 10_000_000)]
    [Display(Name = "Cost (MVR)")]
    public decimal? Cost { get; set; }

    [StringLength(100)]
    [Display(Name = "Performed by")]
    public string? PerformedBy { get; set; }
}

public class Ticket
{
    public int Id { get; set; }

    [StringLength(20)]
    [Display(Name = "Ticket no.")]
    public string Number { get; set; } = string.Empty;

    [Required, StringLength(150)]
    public string Title { get; set; } = string.Empty;

    [Required, StringLength(4000), DataType(DataType.MultilineText)]
    public string Description { get; set; } = string.Empty;

    public TicketCategory Category { get; set; }
    public TicketPriority Priority { get; set; } = TicketPriority.Medium;
    public TicketStatus Status { get; set; } = TicketStatus.Open;

    [Display(Name = "Related asset")]
    public int? AssetId { get; set; }
    public Asset? Asset { get; set; }

    [Display(Name = "Requested for")]
    public int? EmployeeId { get; set; }
    public Employee? Employee { get; set; }

    public string? RequestedById { get; set; }
    public ApplicationUser? RequestedBy { get; set; }

    [Display(Name = "Assigned technician")]
    public string? AssignedToId { get; set; }
    public ApplicationUser? AssignedTo { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ResolvedAt { get; set; }

    [StringLength(2000), DataType(DataType.MultilineText)]
    public string? Resolution { get; set; }

    public ICollection<TicketComment> Comments { get; set; } = new List<TicketComment>();

    public bool IsOpen => Status is TicketStatus.Open or TicketStatus.InProgress or TicketStatus.OnHold;
}

public class TicketComment
{
    public int Id { get; set; }

    public int TicketId { get; set; }
    public Ticket? Ticket { get; set; }

    public string? AuthorId { get; set; }
    public ApplicationUser? Author { get; set; }

    [Required, StringLength(2000)]
    public string Body { get; set; } = string.Empty;

    /// <summary>System-generated entries such as status changes.</summary>
    public bool IsSystem { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public static class Roles
{
    public const string Admin = "Admin";
    public const string Technician = "Technician";
    public const string Staff = "Staff";
    public const string ItTeam = Admin + "," + Technician;

    public static readonly string[] All = { Admin, Technician, Staff };
}
