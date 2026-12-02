using AssetDesk.Web.Data;
using AssetDesk.Web.Infrastructure;
using AssetDesk.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace AssetDesk.Web.Services;

public class TicketService
{
    private readonly AppDbContext _db;
    private readonly TimeProvider _clock;

    public TicketService(AppDbContext db, TimeProvider clock)
    {
        _db = db;
        _clock = clock;
    }

    public async Task<Ticket> CreateAsync(Ticket ticket, string requestedById)
    {
        var now = _clock.GetUtcNow().UtcDateTime;
        ticket.RequestedById = requestedById;
        ticket.CreatedAt = now;
        ticket.UpdatedAt = now;
        ticket.Status = TicketStatus.Open;

        // The ticket number is derived from the identity value, so insert first and
        // then stamp the number inside one transaction. A unique temporary value keeps
        // the unique index on Number safe under concurrent inserts.
        var strategy = _db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var tx = await _db.Database.BeginTransactionAsync();
            ticket.Number = "TMP-" + Guid.NewGuid().ToString("N")[..16];
            if (ticket.Id == 0) _db.Tickets.Add(ticket);
            await _db.SaveChangesAsync();
            ticket.Number = $"TCK-{ticket.Id:D5}";
            await _db.SaveChangesAsync();
            await tx.CommitAsync();
        });
        return ticket;
    }

    public async Task ChangeStatusAsync(Ticket ticket, TicketStatus status, string? resolution, ApplicationUser by)
    {
        if (ticket.Status == status && string.IsNullOrWhiteSpace(resolution)) return;
        var now = _clock.GetUtcNow().UtcDateTime;
        var old = ticket.Status;
        ticket.Status = status;
        ticket.UpdatedAt = now;

        if (status is TicketStatus.Resolved or TicketStatus.Closed)
        {
            ticket.ResolvedAt ??= now;
            if (!string.IsNullOrWhiteSpace(resolution)) ticket.Resolution = resolution.Trim();
        }
        else
        {
            ticket.ResolvedAt = null;
        }

        if (old != status)
            AddSystemComment(ticket, by, $"Status changed from {old.DisplayName()} to {status.DisplayName()}", now);
        await _db.SaveChangesAsync();
    }

    public async Task AssignAsync(Ticket ticket, string? technicianId, ApplicationUser by)
    {
        if (ticket.AssignedToId == technicianId) return;
        var now = _clock.GetUtcNow().UtcDateTime;
        ticket.AssignedToId = technicianId;
        ticket.UpdatedAt = now;

        string message;
        if (technicianId is null)
        {
            message = "Unassigned";
        }
        else
        {
            var tech = await _db.Users.FindAsync(technicianId);
            message = $"Assigned to {tech?.FullName ?? "technician"}";
            if (ticket.Status == TicketStatus.Open) ticket.Status = TicketStatus.InProgress;
        }
        AddSystemComment(ticket, by, message, now);
        await _db.SaveChangesAsync();
    }

    public async Task AddCommentAsync(Ticket ticket, string body, ApplicationUser by)
    {
        var now = _clock.GetUtcNow().UtcDateTime;
        _db.TicketComments.Add(new TicketComment { TicketId = ticket.Id, AuthorId = by.Id, Body = body.Trim(), CreatedAt = now });
        ticket.UpdatedAt = now;
        await _db.SaveChangesAsync();
    }

    private void AddSystemComment(Ticket ticket, ApplicationUser by, string message, DateTime now) =>
        _db.TicketComments.Add(new TicketComment
        {
            TicketId = ticket.Id, AuthorId = by.Id, Body = message, IsSystem = true, CreatedAt = now,
        });
}
