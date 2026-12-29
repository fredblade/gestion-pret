using System.Text.Json;
using GestionPret.Domain;
using GestionPret.Domain.Auditing;
using Microsoft.EntityFrameworkCore;

namespace GestionPret.Infrastructure.Persistence;

/// <summary>
/// Adds audit entries to the current unit of work, so the change and its trace are committed in the
/// same transaction or not at all.
/// </summary>
public sealed class AuditTrail(AppDbContext db)
{
    public async Task RecordAsync(
        string streamId, Actor actor, string action, DateTimeOffset at,
        string? fromStatus = null, string? toStatus = null, object? details = null,
        CancellationToken cancellationToken = default)
    {
        // An entry added earlier in this unit of work is not in the database yet.
        var previous = db.AuditEntries.Local.Where(e => e.StreamId == streamId).MaxBy(e => e.Sequence)
            ?? await db.AuditEntries.AsNoTracking()
                .Where(e => e.StreamId == streamId)
                .OrderByDescending(e => e.Sequence)
                .FirstOrDefaultAsync(cancellationToken);

        var json = details is null ? "" : JsonSerializer.Serialize(details, JsonSerializerOptions.Web);
        db.AuditEntries.Add(AuditEntry.Append(previous, streamId, at, actor, action, fromStatus, toStatus, json));
    }
}
