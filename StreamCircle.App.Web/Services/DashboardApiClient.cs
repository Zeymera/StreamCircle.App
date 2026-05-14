using StreamCircle.App.Contracts.Dashboard;

namespace StreamCircle.App.Web.Services;

internal sealed class DashboardApiClient(HttpClient client)
{
    private static readonly Uri StatsUri  = new("/api/dashboard/stats",  UriKind.Relative);
    private static readonly Uri EventsUri = new("/api/dashboard/events", UriKind.Relative);

    public async Task<DashboardStatsResponse?> GetStatsAsync(CancellationToken ct = default)
    {
        try
        {
            var response = await client.GetAsync(StatsUri, ct);
            if (!response.IsSuccessStatusCode) return null;
            return await response.Content.ReadFromJsonAsync<DashboardStatsResponse>(ct);
        }
        catch { return null; }
    }

    public async Task<IReadOnlyList<DashboardEventItem>> GetRecentEventsAsync(CancellationToken ct = default)
    {
        try
        {
            var response = await client.GetAsync(EventsUri, ct);
            if (!response.IsSuccessStatusCode) return [];
            return await response.Content.ReadFromJsonAsync<IReadOnlyList<DashboardEventItem>>(ct) ?? [];
        }
        catch { return []; }
    }
}
