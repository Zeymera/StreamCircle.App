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
}
