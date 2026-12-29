using GestionPret.Domain;
using GestionPret.Domain.Scoring;
using GestionPret.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace GestionPret.Infrastructure.Seeding;

/// <summary>Reference data every environment needs: roles and a first scoring policy.</summary>
public sealed class DatabaseInitializer(
    AppDbContext db,
    RoleManager<IdentityRole<Guid>> roles,
    UserManager<AppUser> users,
    TimeProvider clock)
{
    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        foreach (var role in Roles.All)
        {
            if (!await roles.RoleExistsAsync(role))
            {
                Ensure(await roles.CreateAsync(new IdentityRole<Guid>(role)));
            }
        }

        if (!await db.ScoringPolicies.AnyAsync(cancellationToken))
        {
            db.ScoringPolicies.Add(new ScoringPolicy
            {
                Version = 1,
                Definition = ScoringPolicyDefinition.Default(),
                ChangeNote = "Politique initiale",
                CreatedByName = "Système",
                CreatedAt = clock.GetUtcNow(),
            });
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    /// <summary>Creates a user with roles, or returns the existing one with that e-mail.</summary>
    public Task<AppUser> EnsureUserAsync(string email, string fullName, string password, params string[] userRoles) =>
        EnsureUserAsync(Guid.CreateVersion7(), email, fullName, password, userRoles);

    /// <summary>Same, with a chosen id: the demo seed needs identical ids from one run to the next.</summary>
    public async Task<AppUser> EnsureUserAsync(Guid id, string email, string fullName, string password, params string[] userRoles)
    {
        var user = await users.FindByEmailAsync(email);
        if (user is not null)
        {
            return user;
        }

        user = new AppUser { Id = id, UserName = email, Email = email, FullName = fullName };
        Ensure(await users.CreateAsync(user, password));
        Ensure(await users.AddToRolesAsync(user, userRoles));
        return user;
    }

    private static void Ensure(IdentityResult result)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(string.Join("; ", result.Errors.Select(e => e.Description)));
        }
    }
}
