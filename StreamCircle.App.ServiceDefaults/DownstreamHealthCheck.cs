using System.Diagnostics;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Microsoft.Extensions.Hosting;

/// <summary>
/// Probes another service's health endpoint so a single /health page can show the whole stack
/// (API, PostgreSQL, web app). Failures are reported as Degraded (HTTP 200) so container
/// healthchecks / autoheal don't restart this service just because a dependency is down.
/// </summary>
public sealed class DownstreamHealthCheck(IHttpClientFactory httpClientFactory, Uri? url, string name) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        var data = new Dictionary<string, object>();
        if (url is null)
            return HealthCheckResult.Degraded($"{name}: health URL not configured", data: data);

        data["endpoint"] = url.GetLeftPart(UriPartial.Path);
        var sw = Stopwatch.StartNew();
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(3));
            using var client = httpClientFactory.CreateClient();
            using var response = await client.GetAsync(url, timeout.Token);
            data["httpStatus"] = (int)response.StatusCode;
            data["responseMs"] = sw.ElapsedMilliseconds;

            try
            {
                var body = await response.Content.ReadAsStringAsync(timeout.Token);
                using var doc = JsonDocument.Parse(body);

                // Lift the downstream entry of the same name (e.g. "postgres" -> serverVersion) into
                // this row so /health stays one flat JSON instead of nesting a second report.
                if (doc.RootElement.TryGetProperty("checks", out var checks) && checks.ValueKind == JsonValueKind.Array)
                {
                    foreach (var entry in checks.EnumerateArray())
                    {
                        if (entry.TryGetProperty("name", out var n) && n.GetString() == name
                            && entry.TryGetProperty("data", out var d) && d.ValueKind == JsonValueKind.Object)
                        {
                            foreach (var p in d.EnumerateObject())
                                data[p.Name] = p.Value.Clone();
                        }
                    }
                }
            }
            catch (JsonException)
            {
                // Non-JSON body (older deployment): the status code alone is still useful.
            }

            return response.IsSuccessStatusCode
                ? HealthCheckResult.Healthy($"{name} reachable", data)
                : HealthCheckResult.Degraded($"{name} returned HTTP {(int)response.StatusCode}", data: data);
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException)
        {
            data["responseMs"] = sw.ElapsedMilliseconds;
            return HealthCheckResult.Degraded($"{name} unreachable", data: data);
        }
    }
}

public static class DownstreamHealthCheckExtensions
{
    /// <summary>Adds a check that probes <paramref name="baseUrl"/> + <paramref name="path"/> (blank base = not configured).</summary>
    // baseUrl comes straight from configuration (a string); parsing happens inside.
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1054:URI parameters should not be strings", Justification = "Value is read from configuration as a string.")]
    public static IHealthChecksBuilder AddDownstreamHealthCheck(
        this IHealthChecksBuilder builder, string name, string? baseUrl, string path)
    {
        ArgumentNullException.ThrowIfNull(builder);
        Uri? url = !string.IsNullOrWhiteSpace(baseUrl)
            && Uri.TryCreate($"{baseUrl.TrimEnd('/')}{path}", UriKind.Absolute, out var u) ? u : null;
        return builder.Add(new HealthCheckRegistration(
            name,
            sp => new DownstreamHealthCheck(sp.GetRequiredService<IHttpClientFactory>(), url, name),
            failureStatus: null,
            tags: ["ready"]));
    }
}
