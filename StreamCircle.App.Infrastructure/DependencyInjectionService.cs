using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StreamCircle.App.Application.Abstractions;
using StreamCircle.App.Infrastructure.Interceptors;
using System.Collections.ObjectModel;

namespace StreamCircle.App.Infrastructure;
public static class DependencyInjectionService
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, string connectionStr)
    {
        services.AddDbContext<AppDbContext>((sp, optionsBuilder) =>
        {
            var currentUserService = sp.GetRequiredService<ICurrentUserService>();
            optionsBuilder.UseNpgsql(connectionStr)
            .AddInterceptors(new AuditInterceptor(currentUserService));
        });

        return services;
    }
}
