using StreamCircle.App.Contracts.Events.Responses;

namespace StreamCircle.App.Web.Services;

internal sealed class GalleryApiClient(HttpClient client)
{
    /// <summary>Returns current share status (no raw token).</summary>
    public async Task<EventShareStatusResponse?> GetShareStatusAsync(Guid eventId, CancellationToken ct = default)
    {
        try
        {
            var response = await client.GetAsync(
                new Uri($"/api/events/{eventId}/share", UriKind.Relative), ct);
            if (!response.IsSuccessStatusCode) return null;
            return await response.Content.ReadFromJsonAsync<EventShareStatusResponse>(ct);
        }
        catch { return null; }
    }

    /// <summary>
    /// Creates a new share link (deactivates any existing one).
    /// Returns the raw token ONCE — caller must save the GalleryUrl immediately.
    /// </summary>
    public async Task<EventShareResponse?> CreateShareAsync(
        Guid eventId, int expiresInDays = 90, CancellationToken ct = default)
    {
        try
        {
            var response = await client.PostAsync(
                new Uri($"/api/events/{eventId}/share?expiresInDays={expiresInDays}", UriKind.Relative),
                null, ct);
            if (!response.IsSuccessStatusCode) return null;
            return await response.Content.ReadFromJsonAsync<EventShareResponse>(ct);
        }
        catch { return null; }
    }

    public async Task<bool> DeactivateShareAsync(Guid eventId, CancellationToken ct = default)
    {
        try
        {
            var response = await client.DeleteAsync(
                new Uri($"/api/events/{eventId}/share", UriKind.Relative), ct);
            return response.IsSuccessStatusCode;
        }
        catch { return false; }
    }

    public async Task<GalleryResponse?> GetGalleryAsync(string token, int page = 1, int size = 30, CancellationToken ct = default)
    {
        try
        {
            var response = await client.GetAsync(
                new Uri($"/api/gallery/{token}?page={page}&size={size}", UriKind.Relative), ct);
            if (!response.IsSuccessStatusCode) return null;
            return await response.Content.ReadFromJsonAsync<GalleryResponse>(ct);
        }
        catch { return null; }
    }
}
