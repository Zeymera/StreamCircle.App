using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Localization;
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
        var supportedCultures = new[] { new CultureInfo("en"), new CultureInfo("tr"), new CultureInfo("nl") };
        webApplication.UseRequestLocalization(new RequestLocalizationOptions
        {
            DefaultRequestCulture    = new RequestCulture("en"),
            SupportedCultures        = supportedCultures,
            SupportedUICultures      = supportedCultures,
            RequestCultureProviders  = [new CookieRequestCultureProvider { CookieName = "StreamCircle.Culture" }]
        });
        return webApplication;

    }
}
