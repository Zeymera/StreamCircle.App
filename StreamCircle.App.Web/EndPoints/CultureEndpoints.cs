using Microsoft.AspNetCore.Localization;

namespace StreamCircle.App.Web.EndPoints;

internal static class CultureEndpoints
{
    public static IEndpointRouteBuilder MapCultureEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/culture/set", (string culture, string? returnUrl, HttpContext ctx) =>
        {
            // Write the correctly-named culture cookie
            ctx.Response.Cookies.Append(
                "StreamCircle.Culture",
                CookieRequestCultureProvider.MakeCookieValue(new RequestCulture(culture)),
                new CookieOptions
                {
                    Expires     = DateTimeOffset.UtcNow.AddYears(1),
                    IsEssential = true,
                    Path        = "/"
                });

            //// Expire the old ASP.NET default cookie name so it is removed from existing browsers
            //ctx.Response.Cookies.Delete(".AspNetCore.Culture");

            var redirect = !string.IsNullOrEmpty(returnUrl)
                           && returnUrl.StartsWith('/')
                           && Uri.IsWellFormedUriString(returnUrl, UriKind.Relative)
                ? returnUrl
                : "/";

            return Results.Redirect(redirect);
        }).AllowAnonymous();

        return app;
    }
}
