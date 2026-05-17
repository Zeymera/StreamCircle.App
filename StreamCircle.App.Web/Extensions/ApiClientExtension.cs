using StreamCircle.App.Web.Services;

namespace StreamCircle.App.Web.Extensions;

internal static class ApiClientExtensions
{
    public static IServiceCollection SetupApi(this IServiceCollection services, Uri gatewayUri)
    {
        services.AddScoped(sp => new AuthApiClient(CreateApiClient(sp, gatewayUri)));
        services.AddScoped(sp => new DashboardApiClient(CreateApiClient(sp, gatewayUri)));
        services.AddScoped(sp => new UserProfileApiClient(CreateApiClient(sp, gatewayUri)));
        services.AddScoped(sp => new EventApiClient(CreateApiClient(sp, gatewayUri)));
        services.AddScoped(sp => new GalleryApiClient(CreateApiClient(sp, gatewayUri)));
        return services;
    }

    private static HttpClient CreateApiClient(IServiceProvider sp, Uri gatewayUri) =>
        new(sp.GetRequiredService<ApiTokenHandler>(), disposeHandler: false)
        {
            BaseAddress = gatewayUri
        };
}
