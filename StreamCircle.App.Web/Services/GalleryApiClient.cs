using StreamCircle.App.Contracts.Events.Responses;
using StreamCircle.App.Web.Extensions;

namespace StreamCircle.App.Web.Services;

internal sealed class GalleryApiClient(HttpClient client)
{
    /// <summary>Returns current share status (no raw token).</summary>
    public async Task<EventShareStatusResponse?> GetShareStatusAsync(Guid eventId, CancellationToken ct = default)
    {
        var response = await client.GetAsync(
            new Uri($"/api/events/{eventId}/share", UriKind.Relative), ct);
        var (data, _) = await response.ReadApiResponseAsync<EventShareStatusResponse>(ct);
        return data;
    }

    /// <summary>
    /// Creates a new share link (deactivates any existing one).
    /// Returns the raw token ONCE — caller must save the GalleryUrl immediately.
    /// </summary>
    public async Task<(EventShareResponse? Data, ApiError? Error)> CreateShareAsync(
        Guid eventId, int expiresInDays = 90, CancellationToken ct = default)
    {
        var response = await client.PostAsync(
            new Uri($"/api/events/{eventId}/share?expiresInDays={expiresInDays}", UriKind.Relative),
            null, ct);
        return await response.ReadApiResponseAsync<EventShareResponse>(ct);
    }

    public async Task<(bool Success, ApiError? Error)> DeactivateShareAsync(Guid eventId, CancellationToken ct = default)
    {
        var response = await client.DeleteAsync(
            new Uri($"/api/events/{eventId}/share", UriKind.Relative), ct);
        var (_, error) = await response.ReadApiResponseAsync<object?>(ct);
        return (error is null, error);
    }

    public async Task<GalleryResponse?> GetGalleryAsync(string token, int page = 1, int size = 30, CancellationToken ct = default)
    {
        var response = await client.GetAsync(
            new Uri($"/api/gallery/{token}?page={page}&size={size}", UriKind.Relative), ct);
        var (data, _) = await response.ReadApiResponseAsync<GalleryResponse>(ct);
        return data;
    }
}
