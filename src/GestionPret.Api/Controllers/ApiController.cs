using GestionPret.Api.Auth;
using GestionPret.Api.Contracts;
using GestionPret.Domain;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GestionPret.Api.Controllers;

[ApiController]
[Produces("application/json")]
public abstract class ApiController : ControllerBase
{
    protected Actor CurrentActor => User.ToActor();

    protected static async Task<PagedResponse<TOut>> PageAsync<TIn, TOut>(
        IQueryable<TIn> query, PageQuery page, Func<TIn, TOut> map, CancellationToken cancellationToken)
    {
        var total = await query.CountAsync(cancellationToken);
        var items = await query.Skip((page.Page - 1) * page.PageSize).Take(page.PageSize).ToListAsync(cancellationToken);
        return new PagedResponse<TOut>(items.Select(map).ToList(), page.Page, page.PageSize, total);
    }
}
