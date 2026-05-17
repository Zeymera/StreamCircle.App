using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using StreamCircle.App.Domain.Users;

namespace StreamCircle.App.Infrastructure;

public sealed class DatabaseMigrationService(AppDbContext appDbContext, IConfiguration configuration)
{
    public async Task MigrateAsync()
    {
        await appDbContext.Database.MigrateAsync();
        await SeedAsync(configuration);
    }

    private async Task SeedAsync(IConfiguration configuration)
    {
        const string adminEmail = "admin@admin.com";
        if (await appDbContext.UserSet.AnyAsync(u => u.EmailAddress == adminEmail))
            return;

        var user = User.Create(adminEmail, "Admin", "Admin");
        user.SetPassword(PasswordHasher.Hash(configuration["AdminPass"]!));
        appDbContext.UserSet.Add(user);
        await appDbContext.SaveChangesAsync();
    }
}
