using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using StreamCircle.App.Domain.AppSettings;
using StreamCircle.App.Domain.DbConnectionString;

namespace StreamCircle.App.Infrastructure;
public static class DependencyInjectionService
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        services.AddDbContext<AppDbContext>((sp, options) =>
        {
            var postgresSettings = sp.GetRequiredService<IOptions<DbSettings>>().Value;
            options.UseNpgsql(ConnectionStringFactory.CreateConnectionString(postgresSettings));
        });

        return services;
    }
}
