using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using StreamCircle.App.Domain.Users;

namespace StreamCircle.App.Infrastructure;

public sealed class DatabaseMigrationService(
    AppDbContext appDbContext,
    IConfiguration configuration,
    ILogger<DatabaseMigrationService> logger)
{
    public async Task MigrateAsync()
    {
        logger.LogInformation("Ensuring citext extension exists...");
        await appDbContext.Database.ExecuteSqlRawAsync("CREATE EXTENSION IF NOT EXISTS citext;");
        logger.LogInformation("citext extension ready.");

        logger.LogInformation("Running database migrations...");
        await appDbContext.Database.MigrateAsync();
        logger.LogInformation("Database migrations completed.");

        await SeedAsync(configuration);
    }

    private async Task SeedAsync(IConfiguration configuration)
    {
        const string adminEmail = "admin@admin.com";
        if (await appDbContext.UserSet.AnyAsync(u => u.EmailAddress == adminEmail))
        {
            logger.LogInformation("Database already seeded, skipping.");
            return;
        }

        var adminPass = configuration["AdminPass"];
        if (string.IsNullOrWhiteSpace(adminPass))
            throw new InvalidOperationException(
                "AdminPass configuration key is required for seeding. Set the AdminPass environment variable.");        
        var user = User.Create(adminEmail, "Admin", "Admin", authProvider: "Local", timeZoneId: "Europe/Amsterdam");
        user.SetPassword(PasswordHasher.Hash(adminPass));
        appDbContext.UserSet.Add(user);
        await appDbContext.SaveChangesAsync();
        logger.LogInformation("Database seeded with admin user.");
    }
}
