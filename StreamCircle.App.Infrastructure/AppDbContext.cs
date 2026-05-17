using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using StreamCircle.App.Domain.Events;
using StreamCircle.App.Domain.Users;
using StreamCircle.App.Infrastructure.Configurations.Users;

namespace StreamCircle.App.Infrastructure;

public sealed class AppDbContext(DbContextOptions<AppDbContext> Options)
    : DbContext(Options), IDataProtectionKeyContext
{
    public DbSet<User> UserSet => Set<User>();
    public DbSet<RefreshToken> RefreshTokenSet => Set<RefreshToken>();
    public DbSet<UserStats> UserStatsSet => Set<UserStats>();
    public DbSet<UserAudit> UserAuditSet => Set<UserAudit>();

    public DbSet<EventAudit>    EventAuditSet    => Set<EventAudit>();
    public DbSet<Event>         EventSet         => Set<Event>();
    public DbSet<EventPurchase> EventPurchaseSet => Set<EventPurchase>();
    public DbSet<StreamCircleItem> StreamCircleItemSet => Set<StreamCircleItem>();
    public DbSet<ShortUrl>      ShortUrlSet      => Set<ShortUrl>();
    public DbSet<EventShare>    EventShareSet    => Set<EventShare>();

    // Data Protection keys — table lives in the public schema alongside other tables
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder) => base.OnConfiguring(optionsBuilder);
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(UserConfiguration).Assembly);
        // Explicitly place the table in the public schema
        modelBuilder.Entity<DataProtectionKey>().ToTable("DataProtectionKeys", schema: "public");
        base.OnModelCreating(modelBuilder);
    }
}



