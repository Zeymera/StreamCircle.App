using StreamCircle.App.Web.Services;

namespace StreamCircle.App.Web.Extensions;

internal static class ApiClientExtensions
{
    public static IServiceCollection SetupApi(this IServiceCollection services, Uri apiUri)
    {
        services.AddScoped(sp => new AuthApiClient(CreateApiClient(sp, apiUri)));
        services.AddScoped(sp => new DashboardApiClient(CreateApiClient(sp, apiUri)));
        services.AddScoped(sp => new UserProfileApiClient(CreateApiClient(sp, apiUri)));
        services.AddScoped(sp => new EventApiClient(CreateApiClient(sp, apiUri)));
        services.AddScoped(sp => new GalleryApiClient(CreateApiClient(sp, apiUri)));
        return services;
    }

    private static HttpClient CreateApiClient(IServiceProvider sp, Uri apiUri) =>
        new(sp.GetRequiredService<ApiTokenHandler>(), disposeHandler: false)
        {
            BaseAddress = apiUri
        };
}
