using StreamCircle.App.Contracts.Events.Requests;
using StreamCircle.App.Contracts.Events.Responses;
using StreamCircle.App.Contracts.Files;
using StreamCircle.App.Contracts.Payments;
using StreamCircle.App.Web.Extensions;

namespace StreamCircle.App.Web.Services;

internal sealed class EventApiClient(HttpClient client)
{
    private static readonly Uri ListUri = new("/api/events", UriKind.Relative);

    public async Task<IReadOnlyList<EventListItem>> GetAllAsync(CancellationToken ct = default)
    {
        var response = await client.GetAsync(ListUri, ct);
        var (data, _) = await response.ReadApiResponseAsync<IReadOnlyList<EventListItem>>(ct);
        return data ?? [];
    }

    public async Task<EventResponse?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        var response = await client.GetAsync(new Uri($"/api/events/{id}", UriKind.Relative), ct);
        var (data, _) = await response.ReadApiResponseAsync<EventResponse>(ct);
        return data;
    }

    public async Task<(EventListItem? Data, ApiError? Error)> CreateAsync(CreateEventRequest request, CancellationToken ct = default)
    {
        var response = await client.PostAsJsonAsync(ListUri, request, ct);
        return await response.ReadApiResponseAsync<EventListItem>(ct);
    }

    public async Task<(EventListItem? Data, ApiError? Error)> UpdateAsync(Guid id, UpdateEventRequest request, CancellationToken ct = default)
    {
        var response = await client.PutAsJsonAsync(new Uri($"/api/events/{id}", UriKind.Relative), request, ct);
        return await response.ReadApiResponseAsync<EventListItem>(ct);
    }

    public async Task<(bool Success, ApiError? Error)> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var response = await client.DeleteAsync(new Uri($"/api/events/{id}", UriKind.Relative), ct);
        var (_, error) = await response.ReadApiResponseAsync<object?>(ct);
        return (error is null, error);
    }

    public async Task<(EventListItem? Data, ApiError? Error)> CancelAsync(Guid id, CancellationToken ct = default)
    {
        var response = await client.PostAsync(
            new Uri($"/api/events/{id}/cancel", UriKind.Relative), null, ct);
        return await response.ReadApiResponseAsync<EventListItem>(ct);
    }

    public async Task<(EventListItem? Data, ApiError? Error)> ArchiveAsync(Guid id, CancellationToken ct = default)
    {
        var response = await client.PostAsync(
            new Uri($"/api/events/{id}/archive", UriKind.Relative), null, ct);
        return await response.ReadApiResponseAsync<EventListItem>(ct);
    }

    public async Task<(FileItem? Item, ApiError? Error)> UploadFileAsync(
        Guid eventId,
        Microsoft.AspNetCore.Components.Forms.IBrowserFile file,
        CancellationToken ct = default)
    {
        const long maxSize = 750L * 1024 * 1024;
        await using var stream = file.OpenReadStream(maxAllowedSize: maxSize, cancellationToken: ct);
        using var content = new StreamContent(stream);
        content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(
            file.ContentType ?? "application/octet-stream");
        using var form = new MultipartFormDataContent();
        form.Add(content, "file", file.Name);
        var response = await client.PostAsync(
            new Uri($"/api/events/{eventId}/files/upload", UriKind.Relative), form, ct);
        return await response.ReadApiResponseAsync<FileItem>(ct);
    }

    public async Task<EventFileStats?> GetFileStatsAsync(Guid eventId, CancellationToken ct = default)
    {
        var response = await client.GetAsync(new Uri($"/api/events/{eventId}/stats", UriKind.Relative), ct);
        var (data, _) = await response.ReadApiResponseAsync<EventFileStats>(ct);
        return data;
    }

    public async Task<(bool Success, ApiError? Error)> UploadCoverPhotoAsync(Guid eventId,
        Microsoft.AspNetCore.Components.Forms.IBrowserFile file,
        CancellationToken ct = default)
    {
        const long maxSize = 10L * 1024 * 1024;
        await using var stream = file.OpenReadStream(maxAllowedSize: maxSize, cancellationToken: ct);
        using var content = new StreamContent(stream);
        content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(
            file.ContentType ?? "image/jpeg");
        using var form = new MultipartFormDataContent();
        form.Add(content, "file", file.Name);
        var response = await client.PostAsync(
            new Uri($"/api/events/{eventId}/cover", UriKind.Relative), form, ct);
        var (_, error) = await response.ReadApiResponseAsync<object?>(ct);
        return (error is null, error);
    }

    public async Task<PresignResponse?> PresignAsync(Guid eventId, PresignRequest request,
        CancellationToken ct = default)
    {
        var response = await client.PostAsJsonAsync(
            new Uri($"/api/events/{eventId}/files/presign", UriKind.Relative), request, ct);
        var (data, _) = await response.ReadApiResponseAsync<PresignResponse>(ct);
        return data;
    }

    public async Task<FileItem?> ConfirmUploadAsync(Guid eventId, Guid fileId,
        ConfirmUploadRequest request, CancellationToken ct = default)
    {
        var response = await client.PostAsJsonAsync(
            new Uri($"/api/events/{eventId}/files/{fileId}/confirm", UriKind.Relative), request, ct);
        var (data, _) = await response.ReadApiResponseAsync<FileItem>(ct);
        return data;
    }

    public async Task<FilePageResponse?> GetFilesAsync(Guid eventId, int page = 1, int size = 20,
        CancellationToken ct = default)
    {
        var response = await client.GetAsync(
            new Uri($"/api/events/{eventId}/files?page={page}&size={size}", UriKind.Relative), ct);
        var (data, _) = await response.ReadApiResponseAsync<FilePageResponse>(ct);
        return data;
    }

    public async Task<bool> DeleteFilesAsync(Guid eventId, IEnumerable<Guid> fileIds,
        CancellationToken ct = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Delete,
            new Uri($"/api/events/{eventId}/files", UriKind.Relative))
        {
            Content = JsonContent.Create(fileIds.ToList()),
        };
        var response = await client.SendAsync(request, ct);
        return response.IsSuccessStatusCode;
    }

    public async Task<EventAnalyticsResponse?> GetAnalyticsAsync(Guid id, CancellationToken ct = default)
    {
        var response = await client.GetAsync(new Uri($"/api/events/{id}/analytics", UriKind.Relative), ct);
        var (data, _) = await response.ReadApiResponseAsync<EventAnalyticsResponse>(ct);
        return data;
    }

    public async Task<AiCoverOptionsResponse?> GenerateAiCoverOptionsAsync(Guid eventId, CancellationToken ct = default)
    {
        // AI cover generation can legitimately fail (Ollama down, slow CPU,
        // model not loaded yet). Catch the specific network/timeout exceptions
        // and return null so the page can show its built-in failure path
        // instead of bubbling into Blazor's red error banner.
        try
        {
            var response = await client.PostAsync(
                new Uri($"/api/events/{eventId}/ai-cover", UriKind.Relative), null, ct);
            var (data, _) = await response.ReadApiResponseAsync<AiCoverOptionsResponse>(ct);
            return data;
        }
        catch (HttpRequestException)  { return null; }
        catch (TaskCanceledException) { return null; }
    }

    public async Task<(bool Success, ApiError? Error)> ApplyAiCoverAsync(Guid eventId, string cacheKey, int index, CancellationToken ct = default)
    {
        var response = await client.PostAsJsonAsync(
            new Uri($"/api/events/{eventId}/ai-cover/apply", UriKind.Relative),
            new ApplyCoverRequest(Guid.Parse(cacheKey), index), ct);
        var (_, error) = await response.ReadApiResponseAsync<object?>(ct);
        return (error is null, error);
    }

    public async Task<(bool Success, ApiError? Error)> ShareViaEmailAsync(Guid eventId, string recipientEmail, CancellationToken ct = default)
    {
        var response = await client.PostAsJsonAsync(
            new Uri($"/api/events/{eventId}/share-email", UriKind.Relative),
            new { RecipientEmail = recipientEmail }, ct);
        var (_, error) = await response.ReadApiResponseAsync<object?>(ct);
        return (error is null, error);
    }

    public async Task<string?> GetQrPngBase64Async(Guid id, string? color = null, CancellationToken ct = default)
    {
        var url = color is not null
            ? $"/api/events/{id}/qr.png?color={Uri.EscapeDataString(color)}"
            : $"/api/events/{id}/qr.png";
        var response = await client.GetAsync(new Uri(url, UriKind.Relative), ct);
        if (!response.IsSuccessStatusCode) return null;
        var bytes = await response.Content.ReadAsByteArrayAsync(ct);
        return $"data:image/png;base64,{Convert.ToBase64String(bytes)}";
    }

    public static Uri GetQrPngUri(Guid id) => new($"/api/events/{id}/qr.png", UriKind.Relative);

    public async Task<(CreateCheckoutResponse? Data, ApiError? Error)> CreateCheckoutAsync(Guid eventId, string currency, string? langCode = null, CancellationToken ct = default)
    {
        var response = await client.PostAsJsonAsync(
            new Uri("/api/payments/checkout", UriKind.Relative),
            new CreateCheckoutRequest(eventId, currency, langCode), ct);
        return await response.ReadApiResponseAsync<CreateCheckoutResponse>(ct);
    }

    public async Task<PurchaseResponse?> GetPurchaseAsync(Guid purchaseId, CancellationToken ct = default)
    {
        var response = await client.GetAsync(new Uri($"/api/payments/purchase/{purchaseId}", UriKind.Relative), ct);
        var (data, _) = await response.ReadApiResponseAsync<PurchaseResponse>(ct);
        return data;
    }
}
