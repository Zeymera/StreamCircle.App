using Microsoft.EntityFrameworkCore;
using StreamCircle.App.Domain;

namespace StreamCircle.App.Infrastructure;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> UserSet => Set<User>();
    public DbSet<AuditLog> AuditLogSet => Set<AuditLog>();
    protected override void OnModelCreating(ModelBuilder modelBuilder) => base.OnModelCreating(modelBuilder);
}
