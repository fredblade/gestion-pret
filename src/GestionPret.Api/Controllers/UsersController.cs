using GestionPret.Api.Contracts;
using GestionPret.Domain;
using GestionPret.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GestionPret.Api.Controllers;

[Route("api/users")]
[Authorize(Roles = Roles.Admin)]
public sealed class UsersController(AppDbContext db, UserManager<AppUser> users, AuditTrail audit, TimeProvider clock) : ApiController
{
    [HttpGet]
    public async Task<PagedResponse<UserResponse>> List([FromQuery] PageQuery page, CancellationToken cancellationToken)
    {
        var total = await db.Users.CountAsync(cancellationToken);
        var slice = await db.Users.AsNoTracking().OrderBy(u => u.Email)
            .Skip((page.Page - 1) * page.PageSize).Take(page.PageSize).ToListAsync(cancellationToken);
        var ids = slice.Select(u => u.Id).ToList();
        var roles = await (from link in db.UserRoles
                           join role in db.Roles on link.RoleId equals role.Id
                           where ids.Contains(link.UserId)
                           select new { link.UserId, role.Name }).ToListAsync(cancellationToken);
        var items = slice
            .Select(u => new UserResponse(u.Id, u.Email!, u.FullName, roles.Where(r => r.UserId == u.Id).Select(r => r.Name!).ToList()))
            .ToList();
        return new PagedResponse<UserResponse>(items, page.Page, page.PageSize, total);
    }

    [HttpPut("{id:guid}/roles")]
    [ProducesResponseType<UserResponse>(200), ProducesResponseType(404), ProducesResponseType(422)]
    public async Task<ActionResult<UserResponse>> SetRoles(Guid id, SetRolesRequest request, CancellationToken cancellationToken)
    {
        var requested = request.Roles.Distinct().ToList();
        if (requested.Except(Roles.All).Any())
        {
            throw new DomainException(DomainError.BusinessRule, "Rôle inconnu.");
        }

        if (id == CurrentActor.Id)
        {
            throw new DomainException(DomainError.Forbidden, "Un administrateur ne peut pas modifier ses propres rôles.");
        }

        if (requested.Contains(Roles.Admin) && (requested.Contains(Roles.Analyst) || requested.Contains(Roles.Manager)))
        {
            throw new DomainException(DomainError.BusinessRule,
                "Séparation des tâches : un administrateur ne peut pas aussi traiter des dossiers.");
        }

        var user = await users.FindByIdAsync(id.ToString());
        if (user is null)
        {
            return NotFound();
        }

        var current = await users.GetRolesAsync(user);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await users.RemoveFromRolesAsync(user, current.Except(requested));
        await users.AddToRolesAsync(user, requested.Except(current));
        await audit.RecordAsync($"user-{id}", CurrentActor, "roles_changed", clock.GetUtcNow(),
            details: new { before = current, after = requested }, cancellationToken: cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new UserResponse(user.Id, user.Email!, user.FullName, requested);
    }
}
