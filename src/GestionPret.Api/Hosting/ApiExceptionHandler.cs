using GestionPret.Domain;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace GestionPret.Api.Hosting;

/// <summary>Turns expected failures into RFC 9457 problem responses; anything else stays a 500.</summary>
public sealed class ApiExceptionHandler(IProblemDetailsService problems, ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        var (status, detail) = exception switch
        {
            DomainException { Error: DomainError.Forbidden } e => (StatusCodes.Status403Forbidden, e.Message),
            DomainException { Error: DomainError.InvalidTransition } e => (StatusCodes.Status409Conflict, e.Message),
            DomainException e => (StatusCodes.Status422UnprocessableEntity, e.Message),
            DbUpdateConcurrencyException or DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } } =>
                (StatusCodes.Status409Conflict, "La demande a été modifiée entre-temps. Rechargez la page et réessayez."),
            _ => (0, ""),
        };

        if (status == 0)
        {
            return false;
        }

        if (status == StatusCodes.Status403Forbidden)
        {
            logger.LogWarning("Refused action on {Path} for {UserId}: {Reason}",
                context.Request.Path, context.User.FindFirst("sub")?.Value, detail);
        }

        context.Response.StatusCode = status;
        return await problems.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            ProblemDetails = new ProblemDetails { Status = status, Detail = detail },
        });
    }
}
