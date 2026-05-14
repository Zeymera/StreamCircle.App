using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace StreamCircle.App.Infrastructure;

//Used only by EF Core tooling(dotnet ef migrations add / database update).
// The connection string here is a placeholder; real connection comes from Aspire at runtime.
internal sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql("Host=localhost;Database=streamcircle_design;Username=postgres;Password=postgres")
            .Options;

        return new AppDbContext(options);
    }
}
