using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StreamCircle.App.Domain.AppSettings;
using StreamCircle.App.Infrastructure.Abstractions;
using StreamCircle.App.Infrastructure.Interceptors;

namespace StreamCircle.App.Infrastructure;
public static partial class DependencyInjectionService
{
    public static IServiceCollection InstallInfrastructure(this IServiceCollection services)
    {
        services.AddSingleton<IEmailCryptoService, EmailCryptoService>();

        services.AddDbContext<AppDbContext>((sp, optionsBuilder) =>
        {
            var options = sp.GetRequiredService<IOptions<DatabaseConnectionStringOption>>();
            var httpContextAccessor = sp.GetRequiredService<IHttpContextAccessor>();
            var timeProvider        = sp.GetRequiredService<TimeProvider>();
            optionsBuilder.UseNpgsql(options.Value.ConnectionString, npgsqlOptions =>
            {
                npgsqlOptions.MigrationsHistoryTable("Migratons");
                npgsqlOptions.ExecutionStrategy(dependencies => new PostgresRetryStrategy(
                    dependencies,
                    sp.GetRequiredService<ILogger<PostgresRetryStrategy>>(),
                    maxRetryCount: 5,
                    maxRetryDelay: TimeSpan.FromSeconds(10)));

            })
            .AddInterceptors(new AuditInterceptor(httpContextAccessor, timeProvider));
#if DEBUG
            optionsBuilder.EnableDetailedErrors(true);
            optionsBuilder.EnableSensitiveDataLogging(true);
#endif

        });
        return services;
    }

    /// <summary>
    /// Creates a context that connects with the migrator role (owner of the database, allowed DDL).
    /// The regular <see cref="AppDbContext"/> uses the restricted app role, which cannot run migrations.
    /// </summary>
    public static AppDbContext CreateMigratorContext(IServiceProvider sp, string migratorConnectionString)
    {
        var optionsBuilder = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(migratorConnectionString, npgsqlOptions => npgsqlOptions.MigrationsHistoryTable("Migratons"))
            .AddInterceptors(new AuditInterceptor(
                sp.GetRequiredService<IHttpContextAccessor>(),
                sp.GetRequiredService<TimeProvider>()));
        return new AppDbContext(optionsBuilder.Options, sp.GetRequiredService<IEmailCryptoService>());
    }
}
