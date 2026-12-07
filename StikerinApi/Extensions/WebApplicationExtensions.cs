using StikerinApi.Data;
using StikerinApi.Interfaces.Services;
using StikerinApi.Models.Constants;
using StikerinApi.Models.Options;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace StikerinApi.Extensions;

public static class WebApplicationExtensions
{
    /// <summary>
    /// Applies EF Core Identity migrations (when enabled) and seeds roles / the admin user.
    /// </summary>
    public static async Task InitializeDatabaseAsync(this WebApplication app)
    {
        await using AsyncServiceScope scope = app.Services.CreateAsyncScope();

        IServiceProvider services = scope.ServiceProvider;
        DatabaseOptions databaseOptions = services.GetRequiredService<IOptions<DatabaseOptions>>().Value;

        if (databaseOptions.ApplyMigrationsOnStartup)
        {
            app.Logger.LogInformation("Applying database migrations");

            ApplicationDbContext dbContext = services.GetRequiredService<ApplicationDbContext>();
            await dbContext.Database.MigrateAsync();
        }

        IIdentityService identityService = services.GetRequiredService<IIdentityService>();
        await identityService.SeedAsync();
    }
}
