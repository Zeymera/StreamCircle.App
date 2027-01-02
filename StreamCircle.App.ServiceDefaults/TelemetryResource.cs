using System.Reflection;
using Microsoft.Extensions.Hosting;
using OpenTelemetry.Resources;

namespace StreamCircle.App.ServiceDefaults;

/// <summary>
/// The OpenTelemetry resource of a service: service.name, service.namespace, service.version, service.instance.id and
/// deployment.environment.name. OTEL_SERVICE_NAME and OTEL_RESOURCE_ATTRIBUTES (docker-compose, the Aspire AppHost) win over
/// these defaults, so the environment detector is added last.
/// </summary>
internal static class TelemetryResource
{
    // service.namespace of every service of this project; service.name is the service itself (webapi, webapp, gateway).
    internal const string ServiceNamespace = "streamcircle";

    internal static void Configure(ResourceBuilder resource, IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(resource);
        ArgumentNullException.ThrowIfNull(environment);

        resource
            .AddService(
                serviceName: environment.ApplicationName,
                serviceNamespace: ServiceNamespace,
                serviceVersion: GetServiceVersion(),
                autoGenerateServiceInstanceId: false,
                serviceInstanceId: Guid.NewGuid().ToString())
            .AddAttributes([new KeyValuePair<string, object>("deployment.environment.name", environment.EnvironmentName.ToLowerInvariant())])
            .AddEnvironmentVariableDetector();
    }

    // "1.0.0+<commit>" when the image is built with SourceRevisionId (see the Dockerfiles); the commit is cut to 12 characters.
    private static string GetServiceVersion()
    {
        var version = Assembly.GetEntryAssembly()?.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (string.IsNullOrWhiteSpace(version))
        {
            return "unknown";
        }

        var commitStart = version.IndexOf('+', StringComparison.Ordinal);
        return commitStart >= 0 && version.Length > commitStart + 13 ? version[..(commitStart + 13)] : version;
    }
}
