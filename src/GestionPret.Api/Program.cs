using System.Security.Cryptography;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using GestionPret.Api.Auth;
using GestionPret.Api.Controllers;
using GestionPret.Api.Hosting;
using GestionPret.Api.Services;
using GestionPret.Infrastructure;
using GestionPret.Infrastructure.Persistence;
using GestionPret.Infrastructure.Seeding;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Scalar.AspNetCore;
using Serilog;
using Serilog.Formatting.Compact;

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;

builder.Services.AddSerilog((_, logging) => logging
    .ReadFrom.Configuration(config)
    .Enrich.FromLogContext()
    .WriteTo.Console(new RenderedCompactJsonFormatter()));

builder.Services.AddInfrastructure(config.GetConnectionString("Database")
    ?? throw new InvalidOperationException("ConnectionStrings:Database is required."));
builder.Services.AddScoped<LoanService>();
builder.Services.AddScoped<DashboardService>();
builder.Services.AddScoped<ExportService>();
builder.Services.AddSingleton<TokenService>();

builder.Services.AddOptions<JwtOptions>().Bind(config.GetSection(JwtOptions.Section))
    .PostConfigure(jwt =>
    {
        // Demo and development: a throwaway key, so none is ever written to the repository.
        if (string.IsNullOrEmpty(jwt.SigningKey) && (builder.Environment.IsDevelopment() || config.GetValue<bool>("Demo:Enabled")))
        {
            jwt.SigningKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
        }
    })
    .Validate(jwt => jwt.SigningKey.Length >= 32, "Jwt:SigningKey must be at least 32 characters.")
    .ValidateOnStart();

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<IOptions<JwtOptions>>((bearer, jwt) =>
    {
        bearer.MapInboundClaims = false;
        bearer.TokenValidationParameters.ValidIssuer = jwt.Value.Issuer;
        bearer.TokenValidationParameters.ValidAudience = jwt.Value.Audience;
        bearer.TokenValidationParameters.IssuerSigningKey = TokenService.SigningKey(jwt.Value);
        bearer.TokenValidationParameters.RoleClaimType = "role";
        bearer.TokenValidationParameters.NameClaimType = "name";
        bearer.TokenValidationParameters.ClockSkew = TimeSpan.FromSeconds(30);
    });
// Secure by default: an endpoint without [AllowAnonymous] requires a signed-in user.
builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

builder.Services.AddRateLimiter(limiter =>
{
    limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    // Settings are read per request so that tests and deployments can override them.
    limiter.AddPolicy(AuthController.RateLimitPolicy, context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = context.RequestServices.GetRequiredService<IConfiguration>().GetValue("RateLimiting:AuthPerMinute", 10),
            Window = TimeSpan.FromMinutes(1),
        }));
    limiter.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirst("sub")?.Value ?? context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 300, Window = TimeSpan.FromMinutes(1) }));
});

if (config.GetValue<bool>("Proxy:Trusted"))
{
    // Only behind a reverse proxy that overwrites X-Forwarded-For (nginx, Azure ingress).
    builder.Services.Configure<ForwardedHeadersOptions>(options =>
    {
        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        options.KnownIPNetworks.Clear();
        options.KnownProxies.Clear();
        // One entry per proxy in front of the API.
        options.ForwardLimit = config.GetValue("Proxy:Hops", 1);
    });
}

builder.Services.AddControllers()
    .AddJsonOptions(json => json.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.ConfigureHttpJsonOptions(json => json.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddOpenApi(options => options.AddDocumentTransformer<BearerSecurityTransformer>());
builder.Services.AddHealthChecks().AddDbContextCheck<AppDbContext>(tags: ["ready"]);

var app = builder.Build();

await StartupTasks.RunAsync(app);

if (config.GetValue<bool>("Proxy:Trusted"))
{
    app.UseForwardedHeaders();
}

app.UseSerilogRequestLogging();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.Use((context, next) =>
{
    context.Response.Headers.XContentTypeOptions = "nosniff";
    context.Response.Headers["Referrer-Policy"] = "no-referrer";
    context.Response.Headers.CacheControl = "no-store";
    return next(context);
});
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();

app.MapControllers();
app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous();
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains("ready") }).AllowAnonymous();

if (app.Environment.IsDevelopment() || config.GetValue<bool>("Demo:Enabled"))
{
    app.MapOpenApi().AllowAnonymous();
    app.MapScalarApiReference().AllowAnonymous();
}

app.Run();

/// <summary>Exposed for the integration tests.</summary>
public partial class Program;
