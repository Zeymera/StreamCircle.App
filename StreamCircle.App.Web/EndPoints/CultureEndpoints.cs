using Microsoft.AspNetCore.Localization;
using StreamCircle.App.Contracts.Common;

namespace StreamCircle.App.Web.EndPoints;

internal static class CultureEndpoints
{
    public static IEndpointRouteBuilder MapCultureEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/culture/set", (string? culture, string? returnUrl, HttpContext ctx) =>
        {
            var supported = new HashSet<string>(SupportedLanguages.Codes, StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrWhiteSpace(culture) || !supported.Contains(culture))
                return Results.Redirect("/");

            ctx.Response.Cookies.Append(
                "StreamCircle.Culture",
                CookieRequestCultureProvider.MakeCookieValue(new RequestCulture(culture)),
                new CookieOptions
                {
                    Expires      = DateTimeOffset.UtcNow.AddYears(1),
                    IsEssential  = true,
                    Path         = "/",
                    HttpOnly     = true,
                    Secure       = true,
                    SameSite     = SameSiteMode.Lax
                });

            var redirect = !string.IsNullOrEmpty(returnUrl)
                           && returnUrl.StartsWith('/', StringComparison.Ordinal)
                           && Uri.IsWellFormedUriString(returnUrl, UriKind.Relative)
                ? returnUrl
                : "/";

            return Results.Redirect(redirect);
        }).AllowAnonymous();

        return app;
    }
}
