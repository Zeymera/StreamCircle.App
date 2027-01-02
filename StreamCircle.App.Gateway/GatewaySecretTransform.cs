using System.Net.Http.Headers;
using StreamCircle.App.ServiceDefaults;
using Yarp.ReverseProxy.Transforms;

namespace StreamCircle.App.Gateway;

// Every request forwarded to one of our own services (the API and the web app) gets the shared secret header. A value the
// caller sent is removed first, so a caller can never supply it. A route to anything else (for example Grafana) gets no header:
// the secret stays inside our own services. Without a configured secret (development) the header is removed and nothing is added.
internal static class GatewaySecretTransform
{
    // Cluster ids of ReverseProxy:Clusters in appsettings.json.
    private static readonly string[] OwnClusters = ["webapi", "webapp"];

    public static IReverseProxyBuilder AddGatewaySecretHeader(this IReverseProxyBuilder proxy)
    {
        ArgumentNullException.ThrowIfNull(proxy);

        proxy.AddTransforms(context =>
        {
            var toOwnService = context.Route.ClusterId is { } clusterId && OwnClusters.Contains(clusterId, StringComparer.Ordinal);
            context.AddRequestTransform(transform =>
            {
                var settings = transform.HttpContext.RequestServices.GetRequiredService<GatewayTrustSettings>();
                ApplyHeader(transform.ProxyRequest.Headers, settings, toOwnService);
                return ValueTask.CompletedTask;
            });
        });
        return proxy;
    }

    internal static void ApplyHeader(HttpRequestHeaders headers, GatewayTrustSettings settings, bool toOwnService)
    {
        headers.Remove(GatewayTrustSettings.HeaderName);
        if (toOwnService && !string.IsNullOrEmpty(settings.SharedSecret))
            headers.TryAddWithoutValidation(GatewayTrustSettings.HeaderName, settings.SharedSecret);
    }
}
