using StreamCircle.App.Web.Services;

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

        // "Download all" ZIP (owner only). The API needs a fresh Bearer token, which a plain browser
        // navigation can't send and the auth cookie no longer holds, so the page first obtains a
        // short-lived single-use ticket from the live circuit (see DownloadTicketStore).
        app.MapGet("/api/events/{eventId:guid}/files/download.zip", ProxyEventZip)
           .AllowAnonymous();

        // In-browser image editor — overwrites an existing file (admin path).
        app.MapPost("/api/files/{fileId:guid}/overwrite-edit", ProxyOverwriteEdit)
           .RequireAuthorization()
           .DisableAntiforgery();

        // Guest-upload-edited proxy (kept for potential future guest editing).
        app.MapPost("/api/events/{eventId:guid}/guest-upload-edited", ProxyUploadEdited)
           .AllowAnonymous()
           .DisableAntiforgery();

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
        Guid fileId, string? download, HttpContext ctx, IHttpClientFactory factory, CancellationToken ct)
    {
        var client   = factory.CreateClient("files-no-redirect");
        // Forward the explicit-download flag so only real downloads are counted by the API.
        // String, not bool: "?download=1" would fail bool binding with a 400.
        var isDownload = download is "1" || string.Equals(download, "true", StringComparison.OrdinalIgnoreCase);
        var path     = isDownload ? $"/api/files/{fileId}?download=1" : $"/api/files/{fileId}";

        // Forward the signed-in user's JWT so the API can recognise the event owner (owner downloads
        // aren't counted). If the token is stale the API answers 401, so retry anonymously.
        var jwt = ctx.User.FindFirst("jwt")?.Value;
        var response = await SendAsync(client, path, jwt, ct);
        if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized && jwt is not null)
        {
            response.Dispose();
            response = await SendAsync(client, path, null, ct);
        }

        // The API redirects downloads and videos to R2. Hand that redirect to the browser so the
        // file comes straight from Cloudflare instead of being streamed through this server.
        if ((int)response.StatusCode is >= 300 and < 400 && response.Headers.Location is { } location)
        {
            response.Dispose();
            return Results.Redirect(location.ToString(), permanent: false);
        }

        if (!response.IsSuccessStatusCode) return Results.NotFound();

        var mime     = response.Content.Headers.ContentType?.MediaType ?? "application/octet-stream";
        var fileName = response.Content.Headers.ContentDisposition?.FileNameStar
                    ?? response.Content.Headers.ContentDisposition?.FileName
                    ?? fileId.ToString();
        var stream   = await response.Content.ReadAsStreamAsync(ct);
        return Results.Stream(stream, mime, fileDownloadName: fileName, enableRangeProcessing: true);
    }

    private static async Task<IResult> ProxyEventZip(
        Guid eventId, string? ticket, DownloadTicketStore tickets, IHttpClientFactory factory, CancellationToken ct)
    {
        var jwt = tickets.Redeem(ticket, eventId);
        if (string.IsNullOrEmpty(jwt)) return Results.Unauthorized();

        var client   = factory.CreateClient("files-no-redirect");
        var response = await SendAsync(client, $"/api/events/{eventId}/files/download.zip", jwt, ct);
        if (!response.IsSuccessStatusCode)
        {
            response.Dispose();
            return Results.NotFound();
        }

        // The ZIP is assembled on the fly from many R2 objects, so unlike single files it has to be
        // streamed through the server.
        var fileName = response.Content.Headers.ContentDisposition?.FileNameStar
                    ?? response.Content.Headers.ContentDisposition?.FileName?.Trim('"')
                    ?? $"event-{eventId}.zip";
        var stream = await response.Content.ReadAsStreamAsync(ct);
        return Results.Stream(stream, "application/zip", fileDownloadName: fileName);
    }

    private static async Task<HttpResponseMessage> SendAsync(
        HttpClient client, string path, string? jwt, CancellationToken ct)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, new Uri(path, UriKind.Relative));
        if (!string.IsNullOrEmpty(jwt))
            req.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", jwt);
        return await client.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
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

    // Buffers the multipart body before forwarding — direct stream forwarding
    // causes StreamCopierTelemetry exceptions over HTTP/2.
    private static async Task<IResult> ForwardMultipart(
        string apiPath, string? jwt, IHttpClientFactory factory, HttpContext ctx, CancellationToken ct)
    {
        using var ms = new MemoryStream();
        await ctx.Request.Body.CopyToAsync(ms, ct);
        ms.Position = 0;

        var client = factory.CreateClient("refresh");
        using var req = new HttpRequestMessage(HttpMethod.Post, new Uri(apiPath, UriKind.Relative));
        req.Content = new StreamContent(ms);
        req.Content.Headers.ContentLength = ms.Length;
        if (!string.IsNullOrEmpty(ctx.Request.ContentType))
            req.Content.Headers.TryAddWithoutValidation("Content-Type", ctx.Request.ContentType);
        if (!string.IsNullOrEmpty(jwt))
            req.Headers.Authorization =
                new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", jwt);

        var response = await client.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
        var body     = await response.Content.ReadAsStringAsync(ct);
        return Results.Text(body,
            response.Content.Headers.ContentType?.ToString() ?? "application/json",
            statusCode: (int)response.StatusCode);
    }

    private static Task<IResult> ProxyOverwriteEdit(
        Guid fileId, HttpContext ctx, IHttpClientFactory factory, CancellationToken ct)
    {
        var jwt = ctx.User.FindFirst("jwt")?.Value;
        return ForwardMultipart($"/api/files/{fileId}/overwrite-edit", jwt, factory, ctx, ct);
    }

    private static Task<IResult> ProxyUploadEdited(
        Guid eventId, HttpContext ctx, IHttpClientFactory factory, CancellationToken ct)
    {
        var jwt = ctx.User.FindFirst("jwt")?.Value;
        return ForwardMultipart($"/api/events/{eventId}/guest-upload-edited", jwt, factory, ctx, ct);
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
