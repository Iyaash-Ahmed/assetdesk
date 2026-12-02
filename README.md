# AssetDesk

IT asset management and helpdesk system for small organisations, built with ASP.NET Core MVC, Entity Framework Core and SQL Server.

AssetDesk keeps a register of every computer, printer, network device and camera, records who has each item and its full history, and gives the IT team a ticket queue for support requests. It is modelled on the day-to-day work of an IT technician in a government office.

![Dashboard](docs/screenshots/dashboard.png)

## Features

**Asset register**
- Hardware inventory with auto-generated asset tags (`AST-0001`), serial numbers, purchase cost, supplier and warranty dates
- Statuses for the full life cycle: in stock, assigned to a person, deployed at a location (shared printers, network, CCTV), in repair and retired
- Check-out and check-in with a complete assignment history for every asset and every employee
- Maintenance log with costs per asset
- Search, filters (category, status, warranty), sorting, paging and CSV export

**Helpdesk**
- Staff raise support tickets and follow their own requests
- Technicians work a queue sorted by urgency, with views for "assigned to me" and "unassigned"
- Assignment, status changes and comments recorded as an activity timeline
- Resolution notes and time-to-resolve tracking; a reply from the requester re-opens a resolved ticket

**Reporting**
- Dashboard with asset value, utilisation, open and urgent tickets, average resolution time and charts
- Warnings for warranties expiring in the next 60 days
- Inventory by category and department, technician workload and out-of-warranty assets
- CSV exports for the asset register, tickets and maintenance log (Excel-compatible)
- Optional T-SQL views and stored procedures for Power BI or Excel ([database/reporting.sql](database/reporting.sql))

**Security**
- ASP.NET Core Identity with three roles: Admin, Technician and Staff
- Every page requires sign-in; role checks on every controller action
- Anti-forgery tokens on all forms, account lockout after failed sign-ins, CSV formula-injection protection

## Tech stack

| Layer | Technology |
| --- | --- |
| Web | ASP.NET Core 8 MVC, Razor views, Bootstrap 5, Chart.js |
| Data | Entity Framework Core 8, SQL Server (SQLite for a zero-setup demo) |
| Auth | ASP.NET Core Identity with role-based authorisation |
| Language | C# 12 |

## Getting started

### Requirements

- [.NET 8 SDK](https://dotnet.microsoft.com/download) or later
- SQL Server: LocalDB (installed with Visual Studio), SQL Server Express or any SQL Server instance

### Run with SQL Server

```bash
git clone https://github.com/Iyaash-Ahmed/assetdesk.git
cd assetdesk
dotnet run --project src/AssetDesk.Web
```

On first start the app applies the EF Core migrations, creates the roles and an administrator, and loads demo data. The default connection string uses LocalDB; change `ConnectionStrings:DefaultConnection` in `src/AssetDesk.Web/appsettings.json` to use another server.

### Quick demo without SQL Server

```bash
dotnet run --project src/AssetDesk.Web -- --Database:Provider=Sqlite
```

This creates a local `assetdesk-demo.db` SQLite file. In Visual Studio, choose the **AssetDesk (SQLite demo)** launch profile.

### Demo accounts

| Role | Email | Password |
| --- | --- | --- |
| Admin | admin@assetdesk.local | Admin@12345 |
| Technician | tech@assetdesk.local | Tech@12345 |
| Staff | staff@assetdesk.local | Staff@12345 |

## Configuration

| Setting | Default | Purpose |
| --- | --- | --- |
| `Database:Provider` | `SqlServer` | `SqlServer` or `Sqlite` |
| `ConnectionStrings:DefaultConnection` | LocalDB | SQL Server connection string |
| `ConnectionStrings:Sqlite` | `Data Source=assetdesk-demo.db` | SQLite file for demo mode |
| `Seed:AdminEmail` / `Seed:AdminPassword` | `admin@assetdesk.local` / `Admin@12345` | First administrator account |
| `Seed:DemoData` | `true` | Load sample departments, employees, assets and tickets |

For a real deployment, set `Seed:DemoData` to `false`, use a strong `Seed:AdminPassword` (for example through an environment variable or user secrets), and change the password after the first sign-in.

## Database

The schema is managed with EF Core migrations in `src/AssetDesk.Web/Data/Migrations`.

- Enum values (status, priority, category) are stored as readable text, so the tables are easy to query directly
- Unique indexes on asset tag, ticket number, staff ID and serial number (filtered, so blanks are allowed)
- Money columns use `decimal(18,2)`; cascading deletes are limited to child records that belong to an asset or ticket
- A ready-to-run script of the full schema is in [database/schema.sql](database/schema.sql)

```bash
# Add a migration after changing the model
dotnet ef migrations add <Name> --project src/AssetDesk.Web --output-dir Data/Migrations

# Generate an idempotent SQL script for a DBA
dotnet ef migrations script --idempotent --project src/AssetDesk.Web -o database/schema.sql
```

## Project structure

```
src/AssetDesk.Web
├── Controllers/      Dashboard, Assets, Maintenance, Tickets, Employees, Reports, Users, Settings, Account
├── Data/             AppDbContext, seeding and EF Core migrations
├── Models/           Entities and enums
├── Services/         Asset assignment, ticket workflow, dashboard metrics
├── ViewModels/       Form and page models
├── Infrastructure/   Paging, CSV export, formatting and badge helpers
├── Views/            Razor views
└── wwwroot/          CSS and front-end libraries
database/             Generated schema script and optional reporting views
docs/screenshots/     Images used in this README
```

## Screenshots

| | |
| --- | --- |
| ![Asset register](docs/screenshots/assets.png) | ![Asset details](docs/screenshots/asset-details.png) |
| Asset register with filters and warranty warnings | Asset details with assignment and maintenance history |
| ![Tickets](docs/screenshots/tickets.png) | ![Ticket details](docs/screenshots/ticket-details.png) |
| Helpdesk queue sorted by urgency | Ticket with activity timeline |
| ![Reports](docs/screenshots/reports.png) | ![Sign in](docs/screenshots/login.png) |
| Reports and exports | Sign-in page |

## Roadmap

- Email notifications for new and updated tickets
- QR code labels for asset tags
- File attachments on tickets
- Software licence tracking

## License

MIT. See [LICENSE](LICENSE).
