using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using StreamCircle.App.Domain.Users;

namespace StreamCircle.App.Infrastructure;

public sealed class DatabaseMigrationService(AppDbContext appDbContext, IConfiguration configuration)
{
    public async Task MigrateAsync()
    {
        await appDbContext.Database.ExecuteSqlRawAsync("CREATE EXTENSION IF NOT EXISTS citext;");
        await appDbContext.Database.MigrateAsync();
        await SeedAsync(configuration);
    }

    private async Task SeedAsync(IConfiguration configuration)
    {
        const string adminEmail = "admin@admin.com";
        if (await appDbContext.UserSet.AnyAsync(u => u.EmailAddress == adminEmail))
            return;

        var adminPass = configuration["AdminPass"];
        if (string.IsNullOrWhiteSpace(adminPass))
            throw new InvalidOperationException(
                "AdminPass configuration key is required for seeding. Set the AdminPass environment variable.");

        var user = User.Create(adminEmail, "Admin", "Admin");
        user.SetPassword(PasswordHasher.Hash(adminPass));
        appDbContext.UserSet.Add(user);
        await appDbContext.SaveChangesAsync();
    }
}
