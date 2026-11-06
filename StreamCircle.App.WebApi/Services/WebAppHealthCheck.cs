using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace StreamCircle.App.WebApi.Services;

/// <summary>
/// Probes the Blazor web app's liveness endpoint. Probes /health/live (not /health) so the
/// two apps never call each other in a loop. A failure is reported as Degraded, not Unhealthy,
/// so /health still returns 200 and the API's container healthcheck isn't tripped by a web app outage.
/// </summary>
internal sealed class WebAppHealthCheck(IHttpClientFactory httpClientFactory, IConfiguration configuration) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct)
    {
        var url = configuration["WebApp:HealthUrl"];
        if (string.IsNullOrWhiteSpace(url))
            return HealthCheckResult.Degraded("WebApp:HealthUrl not configured");

        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(3));
            using var client = httpClientFactory.CreateClient();
            using var response = await client.GetAsync(new Uri(url), timeout.Token);
            return response.IsSuccessStatusCode
                ? HealthCheckResult.Healthy()
                : HealthCheckResult.Degraded($"WebApp returned {(int)response.StatusCode}");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Degraded("WebApp unreachable", ex);
        }
    }
}
