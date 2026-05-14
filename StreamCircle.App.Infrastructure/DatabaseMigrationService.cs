using Microsoft.EntityFrameworkCore;
using StreamCircle.App.Domain.Users;

namespace StreamCircle.App.Infrastructure;

public sealed class DatabaseMigrationService(AppDbContext appDbContext)
{
    public async Task MigrateAsync()
    {
        await appDbContext.Database.MigrateAsync();
        await SeedAsync();
    }

    private async Task SeedAsync()
    {
        const string adminEmail = "admin@admin.com";
        if (await appDbContext.UserSet.AnyAsync(u => u.EmailAddress == adminEmail))
            return;

        var user = User.Create(adminEmail, "Admin", "Admin");
        user.SetPassword(PasswordHasher.Hash("Ac123456"));
        appDbContext.UserSet.Add(user);
        await appDbContext.SaveChangesAsync();
    }
}
