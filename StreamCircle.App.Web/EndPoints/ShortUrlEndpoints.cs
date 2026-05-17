using StreamCircle.App.Contracts.Events.Responses;

namespace StreamCircle.App.Web.EndPoints;

internal static class ShortUrlEndpoints
{
    public static IEndpointRouteBuilder MapShortUrlEndpoints(this IEndpointRouteBuilder app)
    {
        // Guests land here after scanning a QR code: /s/{code}
        app.MapGet("/{code}", async (
            string code,
            HttpContext httpCtx,
            IHttpClientFactory factory,
            ILoggerFactory loggerFactory,
            CancellationToken ct) =>
        {
            var logger = loggerFactory.CreateLogger("ShortUrl");
            var client = factory.CreateClient("refresh"); // bare client, no auth

            Guid eventId;
            try
            {
                var response = await client.GetAsync(new Uri($"/api/short/{code}", UriKind.Relative), ct);
                if (!response.IsSuccessStatusCode)
                {
                    logger.LogWarning("Short code {Code} not found.", code);
                    return Results.Redirect("/not-found");
                }
                eventId = await response.Content.ReadFromJsonAsync<Guid>(ct);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed to resolve short code {Code}.", code);
                return Results.Redirect("/");
            }

            // If the guest has no culture cookie, auto-set it to the event creator's language
            // before entering the Blazor upload page. Doing this here (plain HTTP endpoint)
            // avoids triggering a NavigationException inside Blazor's interactive prerender.
            var cultureCookie = httpCtx.Request.Cookies["StreamCircle.Culture"];
            if (string.IsNullOrEmpty(cultureCookie))
            {
                try
                {
                    var pubResp = await client.GetAsync(new Uri($"/api/events/{eventId}/public", UriKind.Relative), ct);
                    if (pubResp.IsSuccessStatusCode)
                    {
                        var info = await pubResp.Content.ReadFromJsonAsync<EventPublicInfo>(ct);
                        if (!string.IsNullOrEmpty(info?.CreatorLangCode))
                        {
                            var uploadUrl  = $"/upload/{eventId}";
                            var cultureUrl = $"/culture/set?culture={Uri.EscapeDataString(info.CreatorLangCode)}&returnUrl={Uri.EscapeDataString(uploadUrl)}";
                            logger.LogInformation("Short code {Code} → setting culture {Lang} before upload page.", code, info.CreatorLangCode);
                            return Results.Redirect(cultureUrl);
                        }
                    }
                }
                catch { /* non-critical: fall through to normal redirect */ }
            }

            logger.LogInformation("Short code {Code} resolved to event {EventId}.", code, eventId);
            return Results.Redirect($"/upload/{eventId}");
        }).AllowAnonymous();

        return app;
    }
}
