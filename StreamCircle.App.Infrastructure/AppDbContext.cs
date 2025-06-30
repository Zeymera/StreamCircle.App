using Microsoft.EntityFrameworkCore;
using StreamCircle.App.Domain;
using StreamCircle.App.Infrastructure.Configurations;

namespace StreamCircle.App.Infrastructure;

public sealed class AppDbContext(DbContextOptions<AppDbContext> Options) : DbContext(Options)
{
    public DbSet<User> UserSet => Set<User>();
    public DbSet<UserAudit> AuditSet => Set<UserAudit>();
    public DbSet<GatheringAudit> GatheringAuditSet => Set<GatheringAudit>();
    public DbSet<Gathering> GatheringSet => Set<Gathering>();

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder) => base.OnConfiguring(optionsBuilder);
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(UserAuditConfiguration).Assembly);
        base.OnModelCreating(modelBuilder);
    }
}
