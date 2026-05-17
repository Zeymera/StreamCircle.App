using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace StreamCircle.App.Web.Services;

// Minimal context — only maps DataProtectionKeys.
// The table is created by Infrastructure's AppDbContext migration (run by WebApi at startup).
// This context intentionally has no migrations of its own.
internal sealed class DataProtectionDbContext(DbContextOptions<DataProtectionDbContext> options)
    : DbContext(options), IDataProtectionKeyContext
{
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<DataProtectionKey>().ToTable("DataProtectionKeys", schema: "public");
        base.OnModelCreating(modelBuilder);
    }
}
