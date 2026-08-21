using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Localization;
using StreamCircle.App.Contracts.Common;
using System.Globalization;

namespace StreamCircle.App.Web.Extensions;

internal static class WebApplicationExtension
{
    public static WebApplication SetupExceptionHandler(this WebApplication webApplication)
    {
        webApplication.UseExceptionHandler(errorApp => errorApp.Run(async ctx =>
        {
            var feature = ctx.Features.Get<IExceptionHandlerPathFeature>();
            var ex = feature?.Error;

            if (ex is OperationCanceledException && ctx.RequestAborted.IsCancellationRequested)
                return;

            ctx.RequestServices.GetRequiredService<ILogger<Program>>()
                .LogError(ex, "Unhandled exception on {Method} {Path}", ctx.Request.Method, ctx.Request.Path);

            if (!ctx.Response.HasStarted)
            {
                ctx.Response.StatusCode = StatusCodes.Status500InternalServerError;
                try { await ctx.Response.WriteAsJsonAsync(new { error = "An unexpected error occurred." }); }
                catch { /* connection may already be gone */ }
            }
        }));
        return webApplication;
    }

    public static WebApplication SetupLocalization(this WebApplication webApplication)
    {
        var supportedCultures = SupportedLanguages.Codes.Select(c => new CultureInfo(c)).ToArray();
        webApplication.UseRequestLocalization(new RequestLocalizationOptions
        {
            DefaultRequestCulture = new RequestCulture("en"),
            SupportedCultures     = supportedCultures,
            SupportedUICultures   = supportedCultures,
            // Order matters: explicit user pick (cookie set via /culture/set) wins,
            // then the browser's Accept-Language so first-time visitors get their
            // native date/time formats automatically.
            RequestCultureProviders =
            [
                new CookieRequestCultureProvider { CookieName = "StreamCircle.Culture" },
                new AcceptLanguageHeaderRequestCultureProvider(),
            ]
        });
        return webApplication;

    }
}
