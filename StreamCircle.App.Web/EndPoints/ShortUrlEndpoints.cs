using StreamCircle.App.Contracts.Events.Responses;
using StreamCircle.App.Web.Extensions;
using System.Text.RegularExpressions;

namespace StreamCircle.App.Web.EndPoints;

internal static partial class ShortUrlEndpoints
{
    // Short codes are Base62 (0-9, A-Z, a-z), typically 6-10 chars.
    // This pattern filters out reserved paths like "not-found", "favicon.ico", etc.,
    // which would otherwise hit the API and log a noisy "ShortUrl not found" warning.
    [GeneratedRegex("^[0-9A-Za-z]{4,16}$")]
    private static partial Regex ShortCodePattern();

    public static IEndpointRouteBuilder MapShortUrlEndpoints(this IEndpointRouteBuilder app)
    {
        // Guests land here after scanning a QR code: /{code}
        app.MapGet("/{code}", async (
            string code,
            HttpContext httpCtx,
            IHttpClientFactory factory,
            ILoggerFactory loggerFactory,
            CancellationToken ct) =>
        {
            var logger = loggerFactory.CreateLogger("ShortUrl");

            // Skip the API call for paths that obviously aren't short codes
            // (e.g. "not-found", "favicon.ico", "robots.txt").
            if (!ShortCodePattern().IsMatch(code))
                return Results.Redirect("/not-found");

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
                var (resolvedId, _) = await response.ReadApiResponseAsync<Guid>(ct);
                eventId = resolvedId;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed to resolve short code {Code}.", code);
                return Results.Redirect("/");
            }

            // QR codes are event-specific: every scan should open the upload
            // page in the language the host picked when creating the event,
            // regardless of any prior browsing preference the guest had. The
            // guest can still switch via the language switcher inside the
            // upload page if they want.
            try
            {
                var pubResp = await client.GetAsync(new Uri($"/api/events/{eventId}/public", UriKind.Relative), ct);
                if (pubResp.IsSuccessStatusCode)
                {
                    var (info, _) = await pubResp.ReadApiResponseAsync<EventPublicInfo>(ct);
                    if (!string.IsNullOrEmpty(info?.CreatorLangCode))
                    {
                        var uploadUrl  = $"/upload/{eventId}";
                        var cultureUrl = $"/culture/set?culture={Uri.EscapeDataString(info.CreatorLangCode)}&returnUrl={Uri.EscapeDataString(uploadUrl)}";
                        logger.LogInformation("Short code {Code} → forcing culture {Lang} before upload page.", code, info.CreatorLangCode);
                        return Results.Redirect(cultureUrl);
                    }
                }
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Short code {Code}: failed to read creator language; falling through.", code);
            }

            logger.LogInformation("Short code {Code} resolved to event {EventId} (creator language unavailable).", code, eventId);
            return Results.Redirect($"/upload/{eventId}");
        }).AllowAnonymous();

        return app;
    }
}
