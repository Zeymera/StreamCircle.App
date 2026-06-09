namespace StreamCircle.App.Web.EndPoints;

/// <summary>
/// Proxies /api/files/* requests from the browser to the WebApi.
/// The browser only knows the Web server URL; file storage lives on the WebApi.
/// </summary>
internal static class FileProxyEndpoints
{
    public static IEndpointRouteBuilder MapFileProxyEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/files/{fileId:guid}/thumbnail", ProxyThumbnail)
           .AllowAnonymous();

        app.MapGet("/api/files/{fileId:guid}", ProxyFile)
           .AllowAnonymous();

        app.MapGet("/api/events/{eventId:guid}/cover-image", ProxyCoverImage)
           .AllowAnonymous();

        app.MapGet("/api/events/{eventId:guid}/poster", ProxyPoster)
           .AllowAnonymous();

        // GDPR data-export download. The API endpoint (/api/users/me/export)
        // requires Bearer auth which the browser doesn't have, so the webapp
        // proxies the request, reading the JWT from the user's auth cookie.
        app.MapGet("/profile/data-export", ProxyExport)
           .RequireAuthorization();

        return app;
    }

    private static async Task<IResult> ProxyThumbnail(
        Guid fileId, IHttpClientFactory factory, CancellationToken ct)
    {
        var client   = factory.CreateClient("refresh");
        var response = await client.GetAsync(
            new Uri($"/api/files/{fileId}/thumbnail", UriKind.Relative),
            HttpCompletionOption.ResponseHeadersRead, ct);

        if (!response.IsSuccessStatusCode) return Results.NotFound();

        var stream = await response.Content.ReadAsStreamAsync(ct);
        return Results.Stream(stream, "image/jpeg", enableRangeProcessing: false);
    }

    private static async Task<IResult> ProxyFile(
        Guid fileId, IHttpClientFactory factory, CancellationToken ct)
    {
        var client   = factory.CreateClient("refresh");
        var response = await client.GetAsync(
            new Uri($"/api/files/{fileId}", UriKind.Relative),
            HttpCompletionOption.ResponseHeadersRead, ct);

        if (!response.IsSuccessStatusCode) return Results.NotFound();

        var mime     = response.Content.Headers.ContentType?.MediaType ?? "application/octet-stream";
        var fileName = response.Content.Headers.ContentDisposition?.FileNameStar
                    ?? response.Content.Headers.ContentDisposition?.FileName
                    ?? fileId.ToString();
        var stream   = await response.Content.ReadAsStreamAsync(ct);
        return Results.Stream(stream, mime, fileDownloadName: fileName, enableRangeProcessing: true);
    }

    private static async Task<IResult> ProxyCoverImage(
        Guid eventId, IHttpClientFactory factory, CancellationToken ct)
    {
        var client   = factory.CreateClient("refresh");
        var response = await client.GetAsync(
            new Uri($"/api/events/{eventId}/cover-image", UriKind.Relative),
            HttpCompletionOption.ResponseHeadersRead, ct);
        if (!response.IsSuccessStatusCode) return Results.NotFound();
        var stream = await response.Content.ReadAsStreamAsync(ct);
        var mime   = response.Content.Headers.ContentType?.MediaType ?? "image/jpeg";
        return Results.Stream(stream, mime, enableRangeProcessing: false);
    }

    private static async Task<IResult> ProxyPoster(
        Guid eventId, IHttpClientFactory factory, CancellationToken ct)
    {
        var client   = factory.CreateClient("refresh");
        var response = await client.GetAsync(
            new Uri($"/api/events/{eventId}/poster", UriKind.Relative),
            HttpCompletionOption.ResponseHeadersRead, ct);
        if (!response.IsSuccessStatusCode) return Results.NotFound();
        var stream = await response.Content.ReadAsStreamAsync(ct);
        return Results.Stream(stream, "image/png",
            fileDownloadName: $"poster-{eventId}.png", enableRangeProcessing: false);
    }

    private static async Task<IResult> ProxyExport(
        HttpContext ctx, IHttpClientFactory factory, CancellationToken ct)
    {
        // JWT is stored as a claim on the auth cookie (set by ApiTokenHandler on
        // login). Pull it out and forward as a Bearer header to the API.
        var jwt = ctx.User.FindFirst("jwt")?.Value;
        if (string.IsNullOrEmpty(jwt)) return Results.Unauthorized();

        var client = factory.CreateClient("refresh");
        using var req = new HttpRequestMessage(HttpMethod.Get,
            new Uri("/api/users/me/export", UriKind.Relative));
        req.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", jwt);

        var response = await client.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
        if (!response.IsSuccessStatusCode) return Results.StatusCode((int)response.StatusCode);

        var fileName = response.Content.Headers.ContentDisposition?.FileNameStar
                    ?? response.Content.Headers.ContentDisposition?.FileName?.Trim('"')
                    ?? $"streamcircle-export-{DateTime.UtcNow:yyyyMMdd}.json";
        var stream = await response.Content.ReadAsStreamAsync(ct);
        return Results.Stream(stream, "application/json", fileDownloadName: fileName);
    }
}
