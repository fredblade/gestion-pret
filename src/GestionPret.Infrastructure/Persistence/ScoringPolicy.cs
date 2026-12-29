using GestionPret.Domain.Scoring;

namespace GestionPret.Infrastructure.Persistence;

/// <summary>Policy versions are never edited: changing the rules means adding a version.</summary>
public sealed class ScoringPolicy
{
    public int Version { get; set; }
    public required ScoringPolicyDefinition Definition { get; set; }
    public required string ChangeNote { get; set; }
    public required string CreatedByName { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
