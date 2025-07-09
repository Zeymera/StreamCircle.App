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
            if (dbProvider == "Postgres")
            {
                optionsBuilder.UseNpgsql(connectionStr)
                .AddInterceptors(new AuditInterceptor(currentUserService));
            }
        });
        services.AddScoped(typeof(IRepository<,>), typeof(Repository<,>));
        return services;
    }
}
