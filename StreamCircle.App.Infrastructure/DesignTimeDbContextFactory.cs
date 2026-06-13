using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using StreamCircle.App.Infrastructure.Abstractions;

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

        return new AppDbContext(options, new DesignTimeEmailCryptoService());
    }

    // The converter's Encrypt/Decrypt/Hash delegates are never invoked while building the
    // model for migration generation, so a no-op implementation is sufficient here.
    private sealed class DesignTimeEmailCryptoService : IEmailCryptoService
    {
        public byte[] Encrypt(string email) => [];
        public string Decrypt(byte[] encrypted) => string.Empty;
        public string Hash(string email) => string.Empty;
    }
}
