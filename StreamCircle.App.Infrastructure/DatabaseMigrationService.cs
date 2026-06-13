using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using StreamCircle.App.Domain.Users;
using StreamCircle.App.Infrastructure.Abstractions;

namespace StreamCircle.App.Infrastructure;

public sealed class DatabaseMigrationService(
    AppDbContext appDbContext,
    IEmailCryptoService crypto,
    IConfiguration configuration,
    ILogger<DatabaseMigrationService> logger)
{
    public async Task MigrateAsync()
    {
        logger.LogInformation("Database migration starting...");

        logger.LogDebug("Ensuring citext extension exists...");
        await appDbContext.Database.ExecuteSqlRawAsync("CREATE EXTENSION IF NOT EXISTS citext;");
        logger.LogDebug("citext extension ready.");

        logger.LogDebug("Running database migrations...");
        await appDbContext.Database.MigrateAsync();
        logger.LogDebug("Database migrations completed.");

        await SeedAsync(configuration);

        logger.LogInformation("Database migration finished.");
    }

    private async Task SeedAsync(IConfiguration configuration)
    {

        var adminPass = configuration["AdminPass"]; // ADMIN_PASS
        if (string.IsNullOrWhiteSpace(adminPass))
            throw new InvalidOperationException(
                "AdminPass configuration key is required for seeding. Set the AdminPass environment variable.");

        var testUserPass = configuration["TestUserPass"]; // TEST_USER_PASS
        if (string.IsNullOrWhiteSpace(testUserPass))
            throw new InvalidOperationException(
                "TestUserPass configuration key is required for seeding. Set the TestUserPass environment variable.");

        const string adminEmail = "admin@admin.com";
        const string endUserEmail = "test@test.com";
        var adminEmailHash = crypto.Hash(adminEmail);
        var endUserEmailHash = crypto.Hash(endUserEmail);
        int adminUserId = -1;
        int adminRoleId = -1;
        if (!await appDbContext.RoleSet.AnyAsync(u => u.Name == "Admin"))
        {
            var role = Role.Create("Admin");
            appDbContext.RoleSet.Add(role);
            await appDbContext.SaveChangesAsync();
            adminRoleId = role.Id;
            logger.LogDebug("Admin role created.");
        }
        else
        {
            var adminRole = await appDbContext.RoleSet.FirstAsync(u => u.Name == "Admin");
            adminRoleId = adminRole.Id;
            logger.LogDebug("Admin role already exists.");
        }
        if (!await appDbContext.UserSet.AnyAsync(u => u.EmailHash == adminEmailHash))
        {
            var adminUser = User.Create(adminEmail, adminEmailHash, "Admin", "Admin", authProvider: "Local", timeZoneId: "Europe/Amsterdam");
            adminUser.SetPassword(PasswordHasher.Hash(adminPass));
            appDbContext.UserSet.Add(adminUser);
            await appDbContext.SaveChangesAsync();
            adminUserId = adminUser.Id;
            logger.LogDebug("Admin user created.");
        }
        else
        {
            adminUserId = await appDbContext.UserSet
                .Where(u => u.EmailHash == adminEmailHash)
                .Select(u => u.Id)
                .FirstAsync();
            logger.LogDebug("Admin user already exists.");
        }

        if (!await appDbContext.UserSet.AnyAsync(u => u.EmailHash == endUserEmailHash))
        {
            var endUser = User.Create(endUserEmail, endUserEmailHash, "Test", "Test", authProvider: "Local", timeZoneId: "Europe/Amsterdam");
            endUser.SetPassword(PasswordHasher.Hash(testUserPass));
            appDbContext.UserSet.Add(endUser);
            await appDbContext.SaveChangesAsync();
            logger.LogDebug("End user created.");
        }

        if (!await appDbContext.UserRoleSet.AnyAsync(u => u.UserId == adminUserId && u.RoleId == adminRoleId))
        {
            var adminUserRole = UserRole.Create(adminUserId, adminRoleId);
            appDbContext.UserRoleSet.Add(adminUserRole);
            await appDbContext.SaveChangesAsync();
            logger.LogDebug("Admin Role assigned to the admin user.");
        }
        logger.LogDebug("Database seeded with admin user.");
    }
}
