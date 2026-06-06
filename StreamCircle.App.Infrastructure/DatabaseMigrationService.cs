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
        var adminUser = User.Create(adminEmail, "Admin", "Admin", authProvider: "Local", timeZoneId: "Europe/Amsterdam");
        adminUser.SetPassword(PasswordHasher.Hash(adminPass));

        const string endUserEmail = "test@test.com";
        var endUser = User.Create(endUserEmail, "Test", "Test", authProvider: "Local", timeZoneId: "Europe/Amsterdam");
        var endUserPass = configuration["EndUserPass"];
        if (string.IsNullOrWhiteSpace(endUserPass))
            throw new InvalidOperationException(
                "EndUserPass configuration key is required for seeding. Set the EndUserPass environment variable.");
        endUser.SetPassword(PasswordHasher.Hash(endUserPass));
        appDbContext.UserSet.Add(endUser);
        await appDbContext.SaveChangesAsync();
        logger.LogInformation("Database seeded with admin user.");
    }
}
