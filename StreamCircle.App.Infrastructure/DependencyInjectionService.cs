using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StreamCircle.App.Application.Abstractions;
using StreamCircle.App.Domain.Abstractions;
using StreamCircle.App.Infrastructure.Interceptors;
using StreamCircle.App.Infrastructure.Repositories;

namespace StreamCircle.App.Infrastructure;
public static class DependencyInjectionService
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, string dbProvider, string connectionStr)
    {
        services.AddDbContext<AppDbContext>((sp, optionsBuilder) =>
        {
            var currentUserService = sp.GetRequiredService<ICurrentUserService>();
            if (string.IsNullOrWhiteSpace(dbProvider))
            {
                throw new InvalidOperationException("The database provider must be specified.");
            }
            if (string.IsNullOrWhiteSpace(connectionStr))
            {
                throw new InvalidOperationException("The database connection string must be specified.");
            }
            _=dbProvider switch
            {
                "Postgres" => optionsBuilder.UseNpgsql(connectionStr).AddInterceptors(new AuditInterceptor(currentUserService)),
                "SqlServer" => optionsBuilder.UseSqlServer(connectionStr).AddInterceptors(new AuditInterceptor(currentUserService)),
                _ => throw new NotSupportedException($"The database provider '{dbProvider}' is not supported.")
            };
        });
        services.AddScoped(typeof(IRepository<,>), typeof(Repository<,>));
        return services;
    }
}
