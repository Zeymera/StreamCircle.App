using Microsoft.AspNetCore.Diagnostics;

namespace StreamCircle.App.WebApi.Extensions;

internal static class ExceptionExtension
{
    public static WebApplication SetupExceptionHandler(this WebApplication webApplication)
    {
        webApplication.UseExceptionHandler(errorApp => errorApp.Run(async ctx =>
        {
            var feature = ctx.Features.Get<IExceptionHandlerPathFeature>();
            var ex = feature?.Error;

            if (ex is OperationCanceledException && ctx.RequestAborted.IsCancellationRequested)
                return;

            webApplication.Logger.LogError(ex, "Unhandled exception on {Method} {Path}", ctx.Request.Method, ctx.Request.Path);

            if (!ctx.Response.HasStarted)
            {
                ctx.Response.StatusCode  = StatusCodes.Status500InternalServerError;
                ctx.Response.ContentType = "application/problem+json";
                try
                {
                    await ctx.Response.WriteAsJsonAsync(new Microsoft.AspNetCore.Mvc.ProblemDetails
                    {
                        Status   = StatusCodes.Status500InternalServerError,
                        Title    = "An unexpected error occurred.",
                        Instance = ctx.Request.Path
                    });
                }
                catch { /* connection may already be gone */ }
            }
        }));
        return webApplication;
    }
}
