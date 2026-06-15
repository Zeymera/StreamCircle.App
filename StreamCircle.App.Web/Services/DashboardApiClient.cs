using StreamCircle.App.Contracts.Dashboard;
using StreamCircle.App.Web.Extensions;

namespace StreamCircle.App.Web.Services;

internal sealed class DashboardApiClient(HttpClient client)
{
    private static readonly Uri StatsUri  = new("/api/dashboard/stats",  UriKind.Relative);
    private static readonly Uri EventsUri = new("/api/dashboard/events", UriKind.Relative);

    public async Task<DashboardStatsResponse?> GetStatsAsync(CancellationToken ct = default)
    {
        var response = await client.GetAsync(StatsUri, ct);
        var (data, _) = await response.ReadApiResponseAsync<DashboardStatsResponse>(ct);
        return data;
    }

    public async Task<IReadOnlyList<DashboardEventItem>> GetRecentEventsAsync(CancellationToken ct = default)
    {
        var response = await client.GetAsync(EventsUri, ct);
        var (data, _) = await response.ReadApiResponseAsync<IReadOnlyList<DashboardEventItem>>(ct);
        return data ?? [];
    }
}
