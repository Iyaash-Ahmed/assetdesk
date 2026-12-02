using AssetDesk.Web.Data;
using AssetDesk.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace AssetDesk.Web.Services;

public class AssetService
{
    private readonly AppDbContext _db;
    private readonly TimeProvider _clock;

    public AssetService(AppDbContext db, TimeProvider clock)
    {
        _db = db;
        _clock = clock;
    }

    /// <summary>Next free tag in the AST-0001 sequence.</summary>
    public async Task<string> NextAssetTagAsync()
    {
        var tags = await _db.Assets.Where(a => a.AssetTag.StartsWith("AST-")).Select(a => a.AssetTag).ToListAsync();
        var max = tags.Select(t => int.TryParse(t[4..], out var n) ? n : 0).DefaultIfEmpty(0).Max();
        return $"AST-{max + 1:D4}";
    }

    /// <summary>Checks an asset out to an employee and records it in the history.</summary>
    public async Task AssignAsync(Asset asset, int employeeId, string? notes, string recordedBy)
    {
        if (asset.Status == AssetStatus.Retired)
            throw new InvalidOperationException("A retired asset cannot be assigned.");

        var now = _clock.GetUtcNow().UtcDateTime;
        await CloseOpenAssignmentAsync(asset.Id, now);

        asset.AssignedEmployeeId = employeeId;
        asset.Status = AssetStatus.Assigned;
        asset.UpdatedAt = now;
        _db.AssetAssignments.Add(new AssetAssignment
        {
            AssetId = asset.Id, EmployeeId = employeeId, AssignedAt = now, Notes = notes, RecordedBy = recordedBy,
        });
        await _db.SaveChangesAsync();
    }

    /// <summary>Checks an asset back in to the IT store.</summary>
    public async Task ReturnAsync(Asset asset, string? notes, string recordedBy, AssetStatus newStatus = AssetStatus.InStock)
    {
        var now = _clock.GetUtcNow().UtcDateTime;
        await CloseOpenAssignmentAsync(asset.Id, now, notes);
        asset.AssignedEmployeeId = null;
        asset.Status = newStatus;
        asset.UpdatedAt = now;
        await _db.SaveChangesAsync();
    }

    private async Task CloseOpenAssignmentAsync(int assetId, DateTime now, string? notes = null)
    {
        var open = await _db.AssetAssignments.Where(x => x.AssetId == assetId && x.ReturnedAt == null).ToListAsync();
        foreach (var a in open)
        {
            a.ReturnedAt = now;
            if (!string.IsNullOrWhiteSpace(notes))
                a.Notes = string.IsNullOrWhiteSpace(a.Notes) ? notes : $"{a.Notes} | Returned: {notes}";
        }
    }
}
