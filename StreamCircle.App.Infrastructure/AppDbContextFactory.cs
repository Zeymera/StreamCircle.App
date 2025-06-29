using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using StreamCircle.App.Application;

namespace StreamCircle.App.Infrastructure;

public sealed class AppDbContextFactory() : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionString")?? throw new InvalidOperationException("The environment variable 'ConnectionString' must be set.");
        var optionsBuilder = new DbContextOptionsBuilder<AppDbContext>();
        optionsBuilder.UseNpgsql(Environment.GetEnvironmentVariable("ConnectionString"));
        return new AppDbContext(optionsBuilder.Options);
    }
}