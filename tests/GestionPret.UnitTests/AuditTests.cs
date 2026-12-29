using GestionPret.Domain.Auditing;
using static GestionPret.UnitTests.Fixtures;

namespace GestionPret.UnitTests;

public class AuditTests
{
    private static List<AuditEntry> Chain()
    {
        var first = AuditEntry.Append(null, "a", Now, Applicant, "created", null, "Draft", "");
        var second = AuditEntry.Append(first, "a", Now.AddMinutes(1), Applicant, "submitted", "Draft", "Submitted", "{}");
        return [first, second];
    }

    [Fact]
    public void An_untouched_chain_is_valid() => Assert.True(AuditEntry.IsChainValid(Chain()));

    [Fact]
    public void Editing_an_entry_breaks_the_chain()
    {
        var chain = Chain();
        typeof(AuditEntry).GetProperty(nameof(AuditEntry.Details))!.SetValue(chain[0], "modifié");

        Assert.False(AuditEntry.IsChainValid(chain));
    }

    [Fact]
    public void Removing_an_entry_breaks_the_chain() => Assert.False(AuditEntry.IsChainValid(Chain()[1..]));

    [Fact]
    public void Timestamps_are_truncated_to_what_the_database_keeps()
    {
        var entry = AuditEntry.Append(null, "a", Now.AddTicks(7), Applicant, "created", null, null, "");

        Assert.Equal(Now, entry.At);
    }
}
