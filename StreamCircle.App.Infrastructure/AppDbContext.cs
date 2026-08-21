using Microsoft.EntityFrameworkCore;
using StreamCircle.App.Domain.Emails;
using StreamCircle.App.Domain.Events;
using StreamCircle.App.Domain.Settings;
using StreamCircle.App.Domain.Users;
using StreamCircle.App.Infrastructure.Abstractions;
using StreamCircle.App.Infrastructure.Configurations;
using StreamCircle.App.Infrastructure.Configurations.Emails;
using StreamCircle.App.Infrastructure.Configurations.Users;

namespace StreamCircle.App.Infrastructure;

public sealed class AppDbContext(DbContextOptions<AppDbContext> Options, IEmailCryptoService Crypto)
    : DbContext(Options)
{
    public DbSet<User> UserSet => Set<User>();
    public DbSet<RefreshToken> RefreshTokenSet => Set<RefreshToken>();
    public DbSet<EmailVerificationCode> EmailVerificationCodeSet => Set<EmailVerificationCode>();
    public DbSet<UserStats> UserStatsSet => Set<UserStats>();
    public DbSet<UserAudit> UserAuditSet => Set<UserAudit>();

    public DbSet<EventAudit>    EventAuditSet    => Set<EventAudit>();
    public DbSet<Event>         EventSet         => Set<Event>();
    public DbSet<EventPurchase> EventPurchaseSet => Set<EventPurchase>();
    public DbSet<StreamCircleItem> StreamCircleItemSet => Set<StreamCircleItem>();
    public DbSet<ShortUrl>      ShortUrlSet      => Set<ShortUrl>();
    public DbSet<EventShare>    EventShareSet    => Set<EventShare>();

    public DbSet<OutboxEmail>   OutboxEmailSet   => Set<OutboxEmail>();

    public DbSet<Role>     RoleSet     => Set<Role>();
    public DbSet<UserRole> UserRoleSet => Set<UserRole>();

    public DbSet<GlobalSettings> GlobalSettingsSet => Set<GlobalSettings>();

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder) => base.OnConfiguring(optionsBuilder);
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // ICryptoDependentConfiguration implementations need IEmailCryptoService injected via
        // constructor, so they can't be instantiated by ApplyConfigurationsFromAssembly's
        // parameterless Activator.CreateInstance — apply them manually instead.
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(UserConfiguration).Assembly,
            t => !typeof(ICryptoDependentConfiguration).IsAssignableFrom(t));

        modelBuilder.ApplyConfiguration(new UserConfiguration(Crypto));
        modelBuilder.ApplyConfiguration(new OutboxEmailConfiguration(Crypto));
        base.OnModelCreating(modelBuilder);
    }
}



