using StreamCircle.App.Contracts.Events.Requests;
using StreamCircle.App.Contracts.Events.Responses;

namespace StreamCircle.App.Web.Services;

internal sealed class EventApiClient(HttpClient client)
{
    private static readonly Uri ListUri = new("/api/events", UriKind.Relative);

    public async Task<IReadOnlyList<EventListItem>> GetAllAsync(CancellationToken ct = default)
    {
        try
        {
            var response = await client.GetAsync(ListUri, ct);
            if (!response.IsSuccessStatusCode) return [];
            return await response.Content.ReadFromJsonAsync<IReadOnlyList<EventListItem>>(ct) ?? [];
        }
        catch { return []; }
    }

    public async Task<EventResponse?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        try
        {
            var response = await client.GetAsync(new Uri($"/api/events/{id}", UriKind.Relative), ct);
            if (!response.IsSuccessStatusCode) return null;
            return await response.Content.ReadFromJsonAsync<EventResponse>(ct);
        }
        catch { return null; }
    }

    public async Task<EventListItem?> CreateAsync(CreateEventRequest request, CancellationToken ct = default)
    {
        try
        {
            var response = await client.PostAsJsonAsync(ListUri, request, ct);
            if (!response.IsSuccessStatusCode) return null;
            return await response.Content.ReadFromJsonAsync<EventListItem>(ct);
        }
        catch { return null; }
    }

    public async Task<EventListItem?> UpdateAsync(Guid id, UpdateEventRequest request, CancellationToken ct = default)
    {
        try
        {
            var response = await client.PutAsJsonAsync(new Uri($"/api/events/{id}", UriKind.Relative), request, ct);
            if (!response.IsSuccessStatusCode) return null;
            return await response.Content.ReadFromJsonAsync<EventListItem>(ct);
        }
        catch { return null; }
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        try
        {
            var response = await client.DeleteAsync(new Uri($"/api/events/{id}", UriKind.Relative), ct);
            return response.IsSuccessStatusCode;
        }
        catch { return false; }
    }

    public async Task<EventListItem?> CancelAsync(Guid id, CancellationToken ct = default)
    {
        try
        {
            var response = await client.PostAsync(
                new Uri($"/api/events/{id}/cancel", UriKind.Relative), null, ct);
            if (!response.IsSuccessStatusCode) return null;
            return await response.Content.ReadFromJsonAsync<EventListItem>(ct);
        }
        catch { return null; }
    }

    public static Uri GetQrPngUri(Guid id) => new($"/api/events/{id}/qr.png", UriKind.Relative);
}
