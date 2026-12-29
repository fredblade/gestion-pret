using GestionPret.Api.Auth;
using GestionPret.Api.Contracts;
using GestionPret.Domain;
using GestionPret.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace GestionPret.Api.Controllers;

[Route("api/auth")]
public sealed class AuthController(UserManager<AppUser> users, TokenService tokens, ILogger<AuthController> logger) : ApiController
{
    public const string RateLimitPolicy = "auth";

    [HttpPost("login"), AllowAnonymous, EnableRateLimiting(RateLimitPolicy)]
    [ProducesResponseType<SessionResponse>(200), ProducesResponseType(401)]
    public async Task<ActionResult<SessionResponse>> Login(LoginRequest request)
    {
        var user = await users.FindByEmailAsync(request.Email);
        if (user is null || await users.IsLockedOutAsync(user))
        {
            return Refuse(user?.Id);
        }

        if (!await users.CheckPasswordAsync(user, request.Password))
        {
            await users.AccessFailedAsync(user);
            return Refuse(user.Id);
        }

        await users.ResetAccessFailedCountAsync(user);
        return await SessionAsync(user);
    }

    /// <summary>Self-registration only ever creates applicants.</summary>
    [HttpPost("register"), AllowAnonymous, EnableRateLimiting(RateLimitPolicy)]
    [ProducesResponseType<SessionResponse>(200), ProducesResponseType(400)]
    public async Task<ActionResult<SessionResponse>> Register(RegisterRequest request)
    {
        var user = new AppUser
        {
            Id = Guid.CreateVersion7(),
            UserName = request.Email,
            Email = request.Email,
            FullName = request.FullName.Trim(),
        };
        var result = await users.CreateAsync(user, request.Password);
        if (!result.Succeeded)
        {
            // Deliberately vague so that registration does not reveal which addresses have accounts.
            return ValidationProblem("Inscription impossible. Vérifiez l'adresse et la robustesse du mot de passe (12 caractères, majuscule, minuscule, chiffre et symbole).");
        }

        await users.AddToRoleAsync(user, Roles.Applicant);
        return await SessionAsync(user);
    }

    [HttpGet("me")]
    public async Task<ActionResult<UserResponse>> Me()
    {
        var user = await users.FindByIdAsync(CurrentActor.Id.ToString());
        return user is null ? Unauthorized() : new UserResponse(user.Id, user.Email!, user.FullName, [.. await users.GetRolesAsync(user)]);
    }

    private ObjectResult Refuse(Guid? userId)
    {
        logger.LogWarning("Failed sign-in for user {UserId} from {Ip}", userId, HttpContext.Connection.RemoteIpAddress);
        return Problem("Courriel ou mot de passe invalide.", statusCode: StatusCodes.Status401Unauthorized);
    }

    private async Task<SessionResponse> SessionAsync(AppUser user)
    {
        var roles = await users.GetRolesAsync(user);
        var (token, expires) = tokens.Issue(user, roles);
        return new SessionResponse(token, expires, new UserResponse(user.Id, user.Email!, user.FullName, [.. roles]));
    }
}
