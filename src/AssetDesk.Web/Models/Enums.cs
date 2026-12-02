using System.ComponentModel.DataAnnotations;

namespace AssetDesk.Web.Models;

public enum AssetStatus
{
    [Display(Name = "In stock")] InStock = 0,
    /// <summary>Checked out to a named employee.</summary>
    [Display(Name = "Assigned")] Assigned = 1,
    /// <summary>Installed for shared use at a location (printers, network, CCTV).</summary>
    [Display(Name = "Deployed")] Deployed = 2,
    [Display(Name = "In repair")] InRepair = 3,
    [Display(Name = "Retired")] Retired = 4
}

public enum TicketStatus
{
    [Display(Name = "Open")] Open = 0,
    [Display(Name = "In progress")] InProgress = 1,
    [Display(Name = "On hold")] OnHold = 2,
    [Display(Name = "Resolved")] Resolved = 3,
    [Display(Name = "Closed")] Closed = 4
}

public enum TicketPriority
{
    [Display(Name = "Low")] Low = 0,
    [Display(Name = "Medium")] Medium = 1,
    [Display(Name = "High")] High = 2,
    [Display(Name = "Critical")] Critical = 3
}

public enum TicketCategory
{
    [Display(Name = "Hardware")] Hardware = 0,
    [Display(Name = "Software")] Software = 1,
    [Display(Name = "Network")] Network = 2,
    [Display(Name = "Printer")] Printer = 3,
    [Display(Name = "Email and accounts")] EmailAndAccounts = 4,
    [Display(Name = "CCTV")] Cctv = 5,
    [Display(Name = "Other")] Other = 6
}

public enum MaintenanceType
{
    [Display(Name = "Repair")] Repair = 0,
    [Display(Name = "Preventive service")] PreventiveService = 1,
    [Display(Name = "Upgrade")] Upgrade = 2,
    [Display(Name = "Inspection")] Inspection = 3
}
