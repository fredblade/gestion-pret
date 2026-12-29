using Microsoft.AspNetCore.Identity;

namespace GestionPret.Infrastructure.Persistence;

public sealed class AppUser : IdentityUser<Guid>
{
    public string FullName { get; set; } = "";
}
