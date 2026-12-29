using GestionPret.Domain;
using GestionPret.Infrastructure.Persistence;
using GestionPret.Infrastructure.Seeding;
using Microsoft.EntityFrameworkCore;

namespace GestionPret.Api.Hosting;

public static class StartupTasks
{
    public static async Task RunAsync(WebApplication app)
    {
        var config = app.Configuration;
        using var scope = app.Services.CreateScope();
        var services = scope.ServiceProvider;

        if (config.GetValue<bool>("Database:MigrateOnStartup"))
        {
            await services.GetRequiredService<AppDbContext>().Database.MigrateAsync();
            await services.GetRequiredService<DatabaseInitializer>().InitializeAsync();
        }

        // First administrator of a real environment, supplied by the secret store.
        if (config["Bootstrap:AdminEmail"] is { Length: > 0 } email && config["Bootstrap:AdminPassword"] is { Length: > 0 } password)
        {
            await services.GetRequiredService<DatabaseInitializer>().EnsureUserAsync(email, "Administrateur", password, Roles.Admin);
        }

        if (config.GetValue<bool>("Demo:Enabled"))
        {
            var demoPassword = config["Demo:Password"]
                ?? throw new InvalidOperationException("Demo:Password is required when Demo:Enabled is true.");
            await services.GetRequiredService<DemoSeeder>().SeedAsync(demoPassword);
        }
    }
}
