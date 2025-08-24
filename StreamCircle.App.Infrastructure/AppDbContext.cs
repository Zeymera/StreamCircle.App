using Microsoft.EntityFrameworkCore;
using StreamCircle.App.Domain.Events;
using StreamCircle.App.Domain.UserRoles;
using StreamCircle.App.Domain.Users;
using StreamCircle.App.Domain.UserTokens;
using StreamCircle.App.Infrastructure.Configurations.Users;

namespace StreamCircle.App.Infrastructure;

public sealed class AppDbContext(DbContextOptions<AppDbContext> Options) : DbContext(Options)
{
    public DbSet<User> UserSet => Set<User>();
    public DbSet<UserAudit> UserAuditSet => Set<UserAudit>();

    public DbSet<UserToken> UserTokenSet => Set<UserToken>();

    public DbSet<EventAudit> EventAuditSet => Set<EventAudit>();
    public DbSet<Event> EventSet => Set<Event>();
    public DbSet<StreamCircleItem> StreamCircleItemSet => Set<StreamCircleItem>();
    public DbSet<QrCode> QrCodeSet => Set<QrCode>();
    public DbSet<ShortUrl> ShortUrlSet => Set<ShortUrl>();

    public DbSet<UserRole> UserRoleSet => Set<UserRole>();
    public DbSet<UserRoleAudit> UserRoleAuditSet => Set<UserRoleAudit>();

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder) => base.OnConfiguring(optionsBuilder);
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(UserAuditConfiguration).Assembly);
        base.OnModelCreating(modelBuilder);
    }
}
