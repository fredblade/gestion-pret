using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace GestionPret.Domain.Auditing;

/// <summary>
/// One line of the append-only trail. Each entry's hash covers the previous one, so editing or
/// removing a line breaks the chain of its stream.
/// </summary>
public sealed class AuditEntry
{
    public long Id { get; private set; }
    public string StreamId { get; private set; } = "";
    public int Sequence { get; private set; }
    public DateTimeOffset At { get; private set; }
    public Guid ActorId { get; private set; }
    public string ActorName { get; private set; } = "";
    public string Action { get; private set; } = "";
    public string? FromStatus { get; private set; }
    public string? ToStatus { get; private set; }
    public string Details { get; private set; } = "";
    public string PreviousHash { get; private set; } = "";
    public string Hash { get; private set; } = "";

    private AuditEntry() { }

    public static AuditEntry Append(
        AuditEntry? previous, string streamId, DateTimeOffset at, Actor actor,
        string action, string? fromStatus, string? toStatus, string details)
    {
        var entry = new AuditEntry
        {
            StreamId = streamId,
            Sequence = (previous?.Sequence ?? 0) + 1,
            // PostgreSQL keeps microseconds; truncate so the hash survives a round trip.
            At = new DateTimeOffset(at.UtcTicks - (at.UtcTicks % TimeSpan.TicksPerMicrosecond), TimeSpan.Zero),
            ActorId = actor.Id,
            ActorName = actor.Name,
            Action = action,
            FromStatus = fromStatus,
            ToStatus = toStatus,
            Details = details,
            PreviousHash = previous?.Hash ?? "",
        };
        entry.Hash = entry.ComputeHash();
        return entry;
    }

    public string ComputeHash()
    {
        string?[] fields =
        [
            StreamId, Sequence.ToString(CultureInfo.InvariantCulture), At.UtcDateTime.ToString("O", CultureInfo.InvariantCulture),
            ActorId.ToString(), ActorName, Action, FromStatus, ToStatus, Details, PreviousHash,
        ];
        // Length prefixes keep "ab"+"c" and "a"+"bc" distinct.
        var canonical = string.Concat(fields.Select(f => $"{f?.Length ?? -1}:{f}"));
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(canonical)));
    }

    /// <summary>Checks a whole stream, ordered by sequence.</summary>
    public static bool IsChainValid(IReadOnlyList<AuditEntry> stream)
    {
        var previousHash = "";
        for (var i = 0; i < stream.Count; i++)
        {
            var entry = stream[i];
            if (entry.Sequence != i + 1 || entry.PreviousHash != previousHash || entry.Hash != entry.ComputeHash())
            {
                return false;
            }

            previousHash = entry.Hash;
        }

        return true;
    }
}
