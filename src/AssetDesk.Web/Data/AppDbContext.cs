using AssetDesk.Web.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace AssetDesk.Web.Data;

public class AppDbContext : IdentityDbContext<ApplicationUser>
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Department> Departments => Set<Department>();
    public DbSet<AssetCategory> AssetCategories => Set<AssetCategory>();
    public DbSet<Employee> Employees => Set<Employee>();
    public DbSet<Asset> Assets => Set<Asset>();
    public DbSet<AssetAssignment> AssetAssignments => Set<AssetAssignment>();
    public DbSet<MaintenanceRecord> MaintenanceRecords => Set<MaintenanceRecord>();
    public DbSet<Ticket> Tickets => Set<Ticket>();
    public DbSet<TicketComment> TicketComments => Set<TicketComment>();

    protected override void ConfigureConventions(ModelConfigurationBuilder builder)
    {
        // Money columns: decimal(18,2) everywhere.
        builder.Properties<decimal>().HavePrecision(18, 2);
        // Store enums as readable text so the database is easy to query and report on.
        builder.Properties<AssetStatus>().HaveConversion<string>().HaveMaxLength(20);
        builder.Properties<TicketStatus>().HaveConversion<string>().HaveMaxLength(20);
        builder.Properties<TicketPriority>().HaveConversion<string>().HaveMaxLength(20);
        builder.Properties<TicketCategory>().HaveConversion<string>().HaveMaxLength(30);
        builder.Properties<MaintenanceType>().HaveConversion<string>().HaveMaxLength(30);
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<Department>(e =>
        {
            e.HasIndex(x => x.Name).IsUnique();
        });

        builder.Entity<AssetCategory>(e =>
        {
            e.HasIndex(x => x.Name).IsUnique();
        });

        builder.Entity<Employee>(e =>
        {
            e.HasIndex(x => x.StaffNumber).IsUnique().HasFilter("[StaffNumber] IS NOT NULL");
            e.HasIndex(x => x.FullName);
            e.HasOne(x => x.Department).WithMany(d => d.Employees)
                .HasForeignKey(x => x.DepartmentId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Asset>(e =>
        {
            e.HasIndex(x => x.AssetTag).IsUnique();
            e.HasIndex(x => x.SerialNumber).IsUnique().HasFilter("[SerialNumber] IS NOT NULL");
            e.HasIndex(x => new { x.Status, x.CategoryId });
            e.HasIndex(x => x.WarrantyExpiry);
            e.HasOne(x => x.Category).WithMany(c => c.Assets)
                .HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.AssignedEmployee).WithMany(emp => emp.Assets)
                .HasForeignKey(x => x.AssignedEmployeeId).OnDelete(DeleteBehavior.ClientSetNull);
        });

        builder.Entity<AssetAssignment>(e =>
        {
            e.HasIndex(x => new { x.AssetId, x.AssignedAt });
            e.HasOne(x => x.Asset).WithMany(a => a.Assignments)
                .HasForeignKey(x => x.AssetId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Employee).WithMany()
                .HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<MaintenanceRecord>(e =>
        {
            e.HasIndex(x => new { x.AssetId, x.PerformedOn });
            e.HasOne(x => x.Asset).WithMany(a => a.MaintenanceRecords)
                .HasForeignKey(x => x.AssetId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Ticket>(e =>
        {
            e.HasIndex(x => x.Number).IsUnique();
            e.HasIndex(x => new { x.Status, x.Priority });
            e.HasIndex(x => x.CreatedAt);
            e.HasOne(x => x.Asset).WithMany(a => a.Tickets)
                .HasForeignKey(x => x.AssetId).OnDelete(DeleteBehavior.ClientSetNull);
            e.HasOne(x => x.Employee).WithMany()
                .HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.ClientSetNull);
            e.HasOne(x => x.RequestedBy).WithMany()
                .HasForeignKey(x => x.RequestedById).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.AssignedTo).WithMany()
                .HasForeignKey(x => x.AssignedToId).OnDelete(DeleteBehavior.Restrict);
            e.Ignore(x => x.IsOpen);
        });

        builder.Entity<TicketComment>(e =>
        {
            e.HasOne(x => x.Ticket).WithMany(t => t.Comments)
                .HasForeignKey(x => x.TicketId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Author).WithMany()
                .HasForeignKey(x => x.AuthorId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
