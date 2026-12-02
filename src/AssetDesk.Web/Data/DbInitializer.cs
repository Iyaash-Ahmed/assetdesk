using AssetDesk.Web.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace AssetDesk.Web.Data;

/// <summary>
/// Creates or migrates the database, then seeds roles, the first administrator
/// and (optionally) a realistic set of demo data.
/// </summary>
public static class DbInitializer
{
    public static async Task InitializeAsync(IServiceProvider services, IConfiguration config, ILogger logger)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        if (db.Database.IsSqlServer())
        {
            await db.Database.MigrateAsync();
        }
        else
        {
            // SQLite demo mode: build the schema straight from the model.
            await db.Database.EnsureCreatedAsync();
        }

        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var role in Roles.All)
        {
            if (!await roleManager.RoleExistsAsync(role))
                await roleManager.CreateAsync(new IdentityRole(role));
        }

        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var adminEmail = config["Seed:AdminEmail"] ?? "admin@assetdesk.local";
        var adminPassword = config["Seed:AdminPassword"] ?? "Admin@12345";
        var admin = await EnsureUserAsync(userManager, adminEmail, "System Administrator", adminPassword, Roles.Admin, logger);

        if (config.GetValue("Seed:DemoData", false) && !await db.Assets.AnyAsync())
        {
            var tech1 = await EnsureUserAsync(userManager, "tech@assetdesk.local", "Hassan Fayaz", "Tech@12345", Roles.Technician, logger);
            var tech2 = await EnsureUserAsync(userManager, "ibrahim.rasheed@assetdesk.local", "Ibrahim Rasheed", "Tech@12345", Roles.Technician, logger);
            var staff = await EnsureUserAsync(userManager, "staff@assetdesk.local", "Aishath Shiuna", "Staff@12345", Roles.Staff, logger);
            await SeedDemoDataAsync(db, admin, tech1, tech2, staff);
            logger.LogInformation("Demo data seeded.");
        }
    }

    private static async Task<ApplicationUser> EnsureUserAsync(UserManager<ApplicationUser> users, string email, string fullName,
        string password, string role, ILogger logger)
    {
        var user = await users.FindByEmailAsync(email);
        if (user is null)
        {
            user = new ApplicationUser { UserName = email, Email = email, FullName = fullName, EmailConfirmed = true };
            var result = await users.CreateAsync(user, password);
            if (!result.Succeeded)
                throw new InvalidOperationException($"Could not create user {email}: " +
                                                    string.Join("; ", result.Errors.Select(e => e.Description)));
            logger.LogInformation("Created user {Email} ({Role}).", email, role);
        }
        if (!await users.IsInRoleAsync(user, role))
            await users.AddToRoleAsync(user, role);
        return user;
    }

    private static async Task SeedDemoDataAsync(AppDbContext db, ApplicationUser admin, ApplicationUser tech1,
        ApplicationUser tech2, ApplicationUser staff)
    {
        var today = DateTime.Today;
        var now = DateTime.UtcNow;

        // Departments
        var deps = new[]
        {
            new Department { Name = "Administration", Code = "ADM" },
            new Department { Name = "Finance", Code = "FIN" },
            new Department { Name = "Human Resources", Code = "HR" },
            new Department { Name = "Information Technology", Code = "IT" },
            new Department { Name = "Planning and Development", Code = "PLN" },
            new Department { Name = "Public Services", Code = "PSV" },
        };
        db.Departments.AddRange(deps);

        // Categories
        string[] catNames = { "Desktop", "Laptop", "Monitor", "Printer", "Network", "CCTV", "UPS", "Phone", "Server and storage" };
        var cats = catNames.ToDictionary(n => n, n => new AssetCategory { Name = n });
        db.AssetCategories.AddRange(cats.Values);
        await db.SaveChangesAsync();

        Department D(string code) => deps.First(d => d.Code == code);

        // Employees
        var people = new (string Name, string No, string Title, string Dep)[]
        {
            ("Aishath Shiuna", "E1001", "Administrative Officer", "ADM"),
            ("Mohamed Naseem", "E1002", "Director", "ADM"),
            ("Fathimath Zuha", "E1003", "Receptionist", "ADM"),
            ("Ahmed Shifaz", "E1004", "Accountant", "FIN"),
            ("Mariyam Nisha", "E1005", "Finance Officer", "FIN"),
            ("Ali Shamin", "E1006", "Assistant Accountant", "FIN"),
            ("Hawwa Liusha", "E1007", "HR Manager", "HR"),
            ("Aminath Rishfa", "E1008", "HR Officer", "HR"),
            ("Hassan Fayaz", "E1009", "IT Technician", "IT"),
            ("Ibrahim Rasheed", "E1010", "IT Officer", "IT"),
            ("Abdulla Niyaz", "E1011", "Planning Officer", "PLN"),
            ("Khadeeja Zahira", "E1012", "Senior Planner", "PLN"),
            ("Yoosuf Imran", "E1013", "Project Coordinator", "PLN"),
            ("Shiyama Ali", "E1014", "Counter Officer", "PSV"),
            ("Moosa Riyaz", "E1015", "Counter Officer", "PSV"),
            ("Nasreena Ahmed", "E1016", "Public Services Manager", "PSV"),
        };
        var emps = people.Select(p => new Employee
        {
            FullName = p.Name, StaffNumber = p.No, Designation = p.Title, DepartmentId = D(p.Dep).Id,
            Email = p.Name.ToLowerInvariant().Replace(' ', '.') + "@demo-org.mv",
            Phone = "+960 7" + p.No[2..] + "0" + p.No[^2..],
        }).ToList();
        db.Employees.AddRange(emps);
        await db.SaveChangesAsync();
        Employee E(string no) => emps.First(e => e.StaffNumber == no);

        // Assets: (name, category, brand, model, serial prefix, cost, purchased months ago, warranty months, status, employee, location)
        var assetSpecs = new (string Name, string Cat, string Brand, string Model, string Sn, decimal Cost, int Bought, int Warranty, AssetStatus Status, string? Emp, string Loc)[]
        {
            ("Desktop PC", "Desktop", "Dell", "OptiPlex 7010", "DL7010A1", 14500, 30, 36, AssetStatus.Assigned, "E1001", "Admin office"),
            ("Desktop PC", "Desktop", "Dell", "OptiPlex 7010", "DL7010A2", 14500, 30, 36, AssetStatus.Assigned, "E1003", "Reception"),
            ("Desktop PC", "Desktop", "HP", "ProDesk 400 G9", "HP400G9B1", 13200, 20, 36, AssetStatus.Assigned, "E1004", "Finance office"),
            ("Desktop PC", "Desktop", "HP", "ProDesk 400 G9", "HP400G9B2", 13200, 20, 36, AssetStatus.Assigned, "E1005", "Finance office"),
            ("Desktop PC", "Desktop", "HP", "ProDesk 400 G9", "HP400G9B3", 13200, 20, 36, AssetStatus.InRepair, null, "IT store"),
            ("Desktop PC", "Desktop", "Lenovo", "ThinkCentre M70s", "LNM70S01", 12800, 14, 36, AssetStatus.Assigned, "E1014", "Service counter 1"),
            ("Desktop PC", "Desktop", "Lenovo", "ThinkCentre M70s", "LNM70S02", 12800, 14, 36, AssetStatus.Assigned, "E1015", "Service counter 2"),
            ("Desktop PC", "Desktop", "Dell", "OptiPlex 3020", "DL3020X9", 9800, 70, 36, AssetStatus.Retired, null, "IT store"),
            ("Laptop", "Laptop", "Lenovo", "ThinkPad E14 Gen 5", "PF4KQ1A", 17900, 9, 24, AssetStatus.Assigned, "E1002", "Director's office"),
            ("Laptop", "Laptop", "HP", "ProBook 450 G9", "5CD2341HJ", 16400, 22, 24, AssetStatus.Assigned, "E1007", "HR office"),
            ("Laptop", "Laptop", "HP", "ProBook 450 G9", "5CD2341HK", 16400, 22, 24, AssetStatus.Assigned, "E1012", "Planning office"),
            ("Laptop", "Laptop", "Dell", "Latitude 5440", "DLAT5440Q", 18900, 4, 36, AssetStatus.Assigned, "E1010", "IT office"),
            ("Laptop", "Laptop", "Dell", "Latitude 5440", "DLAT5440R", 18900, 4, 36, AssetStatus.InStock, null, "IT store"),
            ("Laptop", "Laptop", "Lenovo", "IdeaPad 3", "PF2ZK8M", 9900, 40, 12, AssetStatus.Assigned, "E1013", "Planning office"),
            ("Monitor 24-inch", "Monitor", "Dell", "P2422H", "CN0P24A1", 3200, 20, 36, AssetStatus.Assigned, "E1004", "Finance office"),
            ("Monitor 24-inch", "Monitor", "Dell", "P2422H", "CN0P24A2", 3200, 20, 36, AssetStatus.Assigned, "E1005", "Finance office"),
            ("Monitor 27-inch", "Monitor", "LG", "27MP400", "LG27MP01", 2900, 11, 24, AssetStatus.Assigned, "E1012", "Planning office"),
            ("Monitor 22-inch", "Monitor", "Samsung", "S22C310", "SMS22C88", 1800, 6, 12, AssetStatus.InStock, null, "IT store"),
            ("Network printer", "Printer", "HP", "LaserJet Pro M404dn", "PHBBK12345", 6400, 34, 36, AssetStatus.Assigned, null, "Admin office"),
            ("Photocopier", "Printer", "Canon", "imageRUNNER 2425", "CNIR2425Z", 38500, 26, 24, AssetStatus.Assigned, null, "Printing room"),
            ("Ink tank printer", "Printer", "Epson", "L3250", "X8JK004512", 3100, 15, 12, AssetStatus.InRepair, null, "IT store"),
            ("Label printer", "Printer", "Brother", "QL-800", "BRQL80071", 2400, 8, 12, AssetStatus.Assigned, null, "Service counter 1"),
            ("Core router", "Network", "MikroTik", "RB4011", "MTRB4011A", 4800, 28, 12, AssetStatus.Assigned, null, "Server room"),
            ("24-port switch", "Network", "TP-Link", "TL-SG3428", "TPSG3428B", 5600, 28, 36, AssetStatus.Assigned, null, "Server room"),
            ("Wi-Fi access point", "Network", "Ubiquiti", "UniFi U6 Lite", "UBU6L001", 2300, 13, 12, AssetStatus.Assigned, null, "Level 1 corridor"),
            ("Wi-Fi access point", "Network", "Ubiquiti", "UniFi U6 Lite", "UBU6L002", 2300, 13, 12, AssetStatus.Assigned, null, "Level 2 corridor"),
            ("Firewall", "Network", "Fortinet", "FortiGate 40F", "FGT40F9921", 9800, 23, 24, AssetStatus.Assigned, null, "Server room"),
            ("Network video recorder", "CCTV", "Hikvision", "DS-7608NI-K2", "HKNVR7608", 5200, 33, 24, AssetStatus.Assigned, null, "Server room"),
            ("IP camera (entrance)", "CCTV", "Hikvision", "DS-2CD1043G2", "HKCAM1043A", 1250, 33, 24, AssetStatus.Assigned, null, "Main entrance"),
            ("IP camera (counter)", "CCTV", "Hikvision", "DS-2CD1043G2", "HKCAM1043B", 1250, 33, 24, AssetStatus.InRepair, null, "Service counters"),
            ("UPS 1500VA", "UPS", "APC", "Back-UPS BX1500", "APCBX15A1", 2700, 23, 24, AssetStatus.Assigned, null, "Server room"),
            ("UPS 650VA", "UPS", "APC", "Back-UPS BX650", "APCBX65B4", 1150, 12, 24, AssetStatus.Assigned, "E1014", "Service counter 1"),
            ("IP desk phone", "Phone", "Yealink", "T31P", "YLT31P0041", 950, 18, 12, AssetStatus.Assigned, "E1003", "Reception"),
            ("IP desk phone", "Phone", "Yealink", "T31P", "YLT31P0042", 950, 18, 12, AssetStatus.Assigned, "E1002", "Director's office"),
            ("File server (NAS)", "Server and storage", "Synology", "DS224+", "SYN224P77", 8900, 10, 24, AssetStatus.Assigned, null, "Server room"),
        };

        var assets = new List<Asset>();
        var n = 1;
        foreach (var s in assetSpecs)
        {
            var status = s.Status == AssetStatus.Assigned && s.Emp is null ? AssetStatus.Deployed : s.Status;
            var purchased = today.AddMonths(-s.Bought).AddDays(-(n * 3 % 25));
            var asset = new Asset
            {
                AssetTag = $"AST-{n:D4}",
                Name = s.Name,
                CategoryId = cats[s.Cat].Id,
                Brand = s.Brand,
                Model = s.Model,
                SerialNumber = s.Sn,
                PurchaseCost = s.Cost,
                PurchaseDate = purchased,
                WarrantyExpiry = purchased.AddMonths(s.Warranty),
                Status = status,
                Location = s.Loc,
                Supplier = n % 3 == 0 ? "Island IT Solutions" : n % 3 == 1 ? "Male' Computer Centre" : "Ocean Tech Pvt Ltd",
                AssignedEmployeeId = s.Emp is null ? null : E(s.Emp).Id,
                CreatedAt = now.AddMonths(-s.Bought),
                UpdatedAt = now.AddDays(-(n % 20)),
            };
            assets.Add(asset);
            n++;
        }
        // Make sure a few warranties expire soon so the dashboard has something to show.
        assets[2].WarrantyExpiry = today.AddDays(12);
        assets[3].WarrantyExpiry = today.AddDays(12);
        assets[18].WarrantyExpiry = today.AddDays(27);
        assets[22].WarrantyExpiry = today.AddDays(41);
        assets[24].WarrantyExpiry = today.AddDays(55);
        db.Assets.AddRange(assets);
        await db.SaveChangesAsync();

        // Assignment history
        foreach (var a in assets.Where(a => a.AssignedEmployeeId.HasValue))
        {
            db.AssetAssignments.Add(new AssetAssignment
            {
                AssetId = a.Id, EmployeeId = a.AssignedEmployeeId!.Value,
                AssignedAt = (a.PurchaseDate ?? today).AddDays(5), RecordedBy = tech1.FullName,
                Notes = "Issued on deployment",
            });
        }
        // A laptop that changed hands
        db.AssetAssignments.Add(new AssetAssignment
        {
            AssetId = assets[13].Id, EmployeeId = E("E1011").Id, AssignedAt = today.AddMonths(-38),
            ReturnedAt = today.AddMonths(-10), RecordedBy = tech2.FullName, Notes = "Returned after role change",
        });
        db.AssetAssignments.Add(new AssetAssignment
        {
            AssetId = assets[4].Id, EmployeeId = E("E1006").Id, AssignedAt = today.AddMonths(-19),
            ReturnedAt = today.AddDays(-6), RecordedBy = tech1.FullName, Notes = "Returned for repair (no display)",
        });

        // Maintenance
        db.MaintenanceRecords.AddRange(
            new MaintenanceRecord { AssetId = assets[19].Id, PerformedOn = today.AddDays(-75), Type = MaintenanceType.PreventiveService, Description = "Quarterly service by vendor, drum cleaned", Cost = 850, PerformedBy = "Canon service engineer" },
            new MaintenanceRecord { AssetId = assets[19].Id, PerformedOn = today.AddDays(-14), Type = MaintenanceType.Repair, Description = "Replaced paper feed roller", Cost = 1200, PerformedBy = "Canon service engineer" },
            new MaintenanceRecord { AssetId = assets[0].Id, PerformedOn = today.AddDays(-120), Type = MaintenanceType.Upgrade, Description = "RAM upgraded from 8 GB to 16 GB", Cost = 950, PerformedBy = tech1.FullName },
            new MaintenanceRecord { AssetId = assets[1].Id, PerformedOn = today.AddDays(-120), Type = MaintenanceType.Upgrade, Description = "RAM upgraded from 8 GB to 16 GB", Cost = 950, PerformedBy = tech1.FullName },
            new MaintenanceRecord { AssetId = assets[13].Id, PerformedOn = today.AddDays(-40), Type = MaintenanceType.Repair, Description = "Replaced worn-out battery", Cost = 1450, PerformedBy = tech2.FullName },
            new MaintenanceRecord { AssetId = assets[30].Id, PerformedOn = today.AddDays(-60), Type = MaintenanceType.Inspection, Description = "Battery self-test passed, runtime 22 min at current load", PerformedBy = tech1.FullName },
            new MaintenanceRecord { AssetId = assets[27].Id, PerformedOn = today.AddDays(-30), Type = MaintenanceType.PreventiveService, Description = "Firmware updated, HDD health checked", PerformedBy = tech2.FullName },
            new MaintenanceRecord { AssetId = assets[20].Id, PerformedOn = today.AddDays(-3), Type = MaintenanceType.Repair, Description = "Print head cleaning, waiting for replacement ink pad", Cost = 300, PerformedBy = tech1.FullName },
            new MaintenanceRecord { AssetId = assets[22].Id, PerformedOn = today.AddDays(-90), Type = MaintenanceType.Upgrade, Description = "RouterOS upgraded to latest stable", PerformedBy = tech2.FullName }
        );
        await db.SaveChangesAsync();

        // Tickets
        var ticketSpecs = new (string Title, string Desc, TicketCategory Cat, TicketPriority Pri, TicketStatus St, int AssetIdx, string? Emp, ApplicationUser? Tech, int DaysAgo)[]
        {
            ("Photocopier jamming on every job", "The Canon copier in the printing room jams on almost every print job since this morning.", TicketCategory.Printer, TicketPriority.High, TicketStatus.Resolved, 19, "E1001", tech1, 16),
            ("Desktop does not power on", "PC shows no display and fans spin briefly then stop.", TicketCategory.Hardware, TicketPriority.High, TicketStatus.InProgress, 4, "E1006", tech1, 7),
            ("Cannot access shared Finance folder", "Getting 'access denied' when opening the Finance share on the NAS.", TicketCategory.Network, TicketPriority.Medium, TicketStatus.Open, 34, "E1005", null, 1),
            ("Email not syncing on laptop", "Outlook shows 'disconnected' and no new emails since yesterday.", TicketCategory.EmailAndAccounts, TicketPriority.Medium, TicketStatus.InProgress, 8, "E1002", tech2, 2),
            ("Counter camera offline", "Camera covering the service counters shows 'no signal' on the NVR.", TicketCategory.Cctv, TicketPriority.High, TicketStatus.OnHold, 29, null, tech2, 9),
            ("Wi-Fi drops on level 2", "Wi-Fi keeps disconnecting in the level 2 meeting room.", TicketCategory.Network, TicketPriority.Medium, TicketStatus.Open, 25, "E1012", null, 0),
            ("New staff account for HR officer", "Please create email and system accounts for the new HR officer starting Sunday.", TicketCategory.EmailAndAccounts, TicketPriority.Low, TicketStatus.Closed, -1, "E1007", tech2, 28),
            ("Ink tank printer printing blank pages", "Epson printer prints blank pages even after refilling ink.", TicketCategory.Printer, TicketPriority.Low, TicketStatus.InProgress, 20, "E1014", tech1, 5),
            ("Install accounting software update", "Vendor released an update for the accounting system; please install on Finance PCs.", TicketCategory.Software, TicketPriority.Medium, TicketStatus.Resolved, 2, "E1004", tech1, 12),
            ("Laptop running very slow", "IdeaPad takes several minutes to start and apps freeze.", TicketCategory.Hardware, TicketPriority.Medium, TicketStatus.Open, 13, "E1013", null, 3),
            ("Label printer not detected", "Counter PC no longer detects the Brother label printer after Windows update.", TicketCategory.Printer, TicketPriority.Medium, TicketStatus.Resolved, 21, "E1014", tech1, 20),
            ("Request: second monitor", "Requesting a second monitor for budget preparation work.", TicketCategory.Hardware, TicketPriority.Low, TicketStatus.Open, -1, "E1005", null, 4),
            ("UPS beeping in server room", "The APC UPS in the server room beeps every few minutes.", TicketCategory.Hardware, TicketPriority.Critical, TicketStatus.Resolved, 30, null, tech2, 33),
            ("Phone has no dial tone", "Reception IP phone shows 'registration failed'.", TicketCategory.Network, TicketPriority.High, TicketStatus.Closed, 32, "E1003", tech1, 45),
            ("Antivirus expired warning", "Security software on the director's laptop says the licence has expired.", TicketCategory.Software, TicketPriority.Medium, TicketStatus.Open, 8, "E1002", tech2, 0),
        };

        var tickets = new List<Ticket>();
        var t = 1;
        foreach (var s in ticketSpecs)
        {
            var created = now.AddDays(-s.DaysAgo).AddHours(-(t * 5 % 9));
            var ticket = new Ticket
            {
                Number = $"TCK-{t:D5}",
                Title = s.Title,
                Description = s.Desc,
                Category = s.Cat,
                Priority = s.Pri,
                Status = s.St,
                AssetId = s.AssetIdx >= 0 ? assets[s.AssetIdx].Id : null,
                EmployeeId = s.Emp is null ? null : E(s.Emp).Id,
                RequestedById = s.Emp == "E1001" || s.Emp == "E1014" ? staff.Id : admin.Id,
                AssignedToId = s.Tech?.Id,
                CreatedAt = created,
                UpdatedAt = created.AddHours(6),
            };
            if (s.St is TicketStatus.Resolved or TicketStatus.Closed)
            {
                ticket.ResolvedAt = created.AddHours(3 + t % 30);
                ticket.Resolution = s.Cat switch
                {
                    TicketCategory.Printer => "Cleaned and replaced worn parts. Test prints OK.",
                    TicketCategory.EmailAndAccounts => "Accounts created and credentials handed over.",
                    TicketCategory.Software => "Update installed and verified with the user.",
                    TicketCategory.Network => "Re-registered device on the PBX. Calls working.",
                    _ => "Issue fixed and verified with the user.",
                };
                ticket.UpdatedAt = ticket.ResolvedAt.Value;
            }
            tickets.Add(ticket);
            t++;
        }
        db.Tickets.AddRange(tickets);
        await db.SaveChangesAsync();

        // Comments
        void C(int idx, ApplicationUser author, string body, int hoursAfter, bool system = false) =>
            db.TicketComments.Add(new TicketComment
            {
                TicketId = tickets[idx].Id, AuthorId = author.Id, Body = body, IsSystem = system,
                CreatedAt = tickets[idx].CreatedAt.AddHours(hoursAfter),
            });

        C(0, admin, "Assigned to Hassan Fayaz", 1, true);
        C(0, tech1, "Checked the feed path. Pick-up roller is worn, vendor called.", 2);
        C(0, tech1, "Status changed from In progress to Resolved", 50, true);
        C(1, admin, "Assigned to Hassan Fayaz", 1, true);
        C(1, tech1, "Power supply suspected. Unit taken to the IT store for testing, user given a spare laptop.", 3);
        C(3, admin, "Assigned to Ibrahim Rasheed", 1, true);
        C(3, tech2, "Mail profile corrupted. Rebuilding the profile this afternoon.", 2);
        C(4, tech2, "Camera not getting PoE. Waiting for replacement injector from supplier.", 4);
        C(4, tech2, "Status changed from In progress to On hold", 4, true);
        C(7, tech1, "Running head cleaning cycles; ink pad replacement ordered.", 5);
        C(12, tech2, "Battery failed self-test. Replaced battery cartridge, alarm cleared.", 2);
        await db.SaveChangesAsync();
    }
}
