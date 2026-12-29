using System.Security.Claims;
using GestionPret.Domain;

namespace GestionPret.Api.Auth;

public static class ActorExtensions
{
    public static Actor ToActor(this ClaimsPrincipal principal) => new(
        Guid.Parse(principal.FindFirstValue("sub")!),
        principal.FindFirstValue("name") ?? "",
        principal.FindAll("role").Select(c => c.Value).ToList());

    /// <summary>Staff who work on other people's files.</summary>
    public static bool IsLoanStaff(this Actor actor) => actor.Is(Domain.Roles.Analyst) || actor.Is(Domain.Roles.Manager);
}
