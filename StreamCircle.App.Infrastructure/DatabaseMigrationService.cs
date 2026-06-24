using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using StreamCircle.App.Domain.Enums;
using StreamCircle.App.Domain.Events;
using StreamCircle.App.Domain.Users;
using StreamCircle.App.Infrastructure.Abstractions;
#if DEBUG
using System.Security.Cryptography;
using System.Text;
#endif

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

#if DEBUG
        await SeedTestEventAsync(configuration);
#endif
    }

#if DEBUG
    private async Task SeedTestEventAsync(IConfiguration cfg)
    {
        const string testEmail     = "test@test.com";
        var          testEmailHash = crypto.Hash(testEmail);

        var testUserId = await appDbContext.UserSet
            .Where(u => u.EmailHash == testEmailHash)
            .Select(u => u.Id)
            .FirstOrDefaultAsync();

        if (testUserId == default)
        {
            logger.LogDebug("Test user not found; skipping test event seed.");
            return;
        }

        if (await appDbContext.EventSet.AnyAsync(e => e.UserId == testUserId))
        {
            logger.LogDebug("Test event already seeded; skipping.");
            return;
        }

        var testEvent = Event.Create(
            testUserId,
            "Test Wedding Event",
            "Welcome to Our Special Day!",
            DateTime.UtcNow.AddDays(30),
            "Amsterdam, Netherlands",
            "A test event for development purposes.",
            EventOccasion.Wedding,
            fileLimit: EventPlan.EventPass.GetFileLimit());

        testEvent.Activate();
        appDbContext.EventSet.Add(testEvent);
        await appDbContext.SaveChangesAsync();
        logger.LogDebug("Test event created: {EventId}", testEvent.Id);

        var purchase = EventPurchase.Create(
            testUserId, EventPlan.EventPass,
            "seed_stripe_session_test", testEvent.Id,
            "USD", TimeProvider.System);
        purchase.Complete("seed_payment_intent_test", DateTimeOffset.UtcNow);
        purchase.LinkEvent();
        appDbContext.EventPurchaseSet.Add(purchase);
        await appDbContext.SaveChangesAsync();
        logger.LogDebug("Test purchase seeded as Used for event {EventId}", testEvent.Id);

        var shortUrlBase = (cfg["AppSettings:ShortUrlBase"] ?? "https://streamcircle.app").TrimEnd('/');
        var shortCode    = BuildSeedShortCode(testUserId, testEvent.Id);
        var originalUrl  = new Uri($"{shortUrlBase}/upload/{testEvent.Id}");
        var generatedUrl = new Uri($"{shortUrlBase}/{shortCode}");
        appDbContext.ShortUrlSet.Add(ShortUrl.Create(testEvent.Id, originalUrl, generatedUrl));
        await appDbContext.SaveChangesAsync();
        logger.LogDebug("Test ShortUrl seeded: {ShortUrl}", generatedUrl);
    }

    // Mirrors UrlShorterService.GenerateShortCode so the seed produces the same
    // code that the payment flow would have generated for this user/event pair.
    private static string BuildSeedShortCode(int userId, Guid eventId)
    {
        var input = $"{userId:N}{eventId:N}";
        var hash  = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Base62Encode(hash[..6]);
    }

    private static string Base62Encode(byte[] bytes)
    {
        const string chars = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz";
        var value = 0UL;
        foreach (var b in bytes)
            value = value * 256 + b;
        var sb = new StringBuilder();
        do
        {
            sb.Insert(0, chars[(int)(value % 62)]);
            value /= 62;
        } while (value > 0);
        return sb.ToString();
    }
#endif
}
