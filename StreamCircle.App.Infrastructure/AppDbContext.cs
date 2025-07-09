using Microsoft.EntityFrameworkCore;
using StreamCircle.App.Domain.Events;
using StreamCircle.App.Domain.Roles;
using StreamCircle.App.Domain.Streams;
using StreamCircle.App.Domain.Urls;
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

    public DbSet<Role> RoleSet => Set<Role>();
    public DbSet<RoleAudit> RoleAuditSet => Set<RoleAudit>();

    public DbSet<EventAudit> EventAuditSet => Set<EventAudit>();
    public DbSet<Event> EventSet => Set<Event>();

    public DbSet<ShortUrl> ShortUrlSet => Set<ShortUrl>();
    public DbSet<ShortUrlAudit> ShortUrlAuditSet => Set<ShortUrlAudit>();

    public DbSet<UserRole> UserRoleSet => Set<UserRole>();
    public DbSet<UserRoleAudit> UserRoleAuditSet => Set<UserRoleAudit>();

    public DbSet<Image> ImageSet => Set<Image>();
    public DbSet<ImageAudit> ImageAuditSet => Set<ImageAudit>();
    public DbSet<Video> VideoSet => Set<Video>();
    public DbSet<VideoAudit> VideoAuditSet => Set<VideoAudit>();
    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder) => base.OnConfiguring(optionsBuilder);
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(UserAuditConfiguration).Assembly);
        base.OnModelCreating(modelBuilder);
    }
}
