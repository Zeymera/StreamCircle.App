using Microsoft.AspNetCore.Diagnostics;
using StreamCircle.App.Contracts.Common;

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
                ctx.Response.ContentType = "application/json";
                try
                {
                    await ctx.Response.WriteAsJsonAsync(ApiResponse.Error<object?>(
                        StatusCodes.Status500InternalServerError, "internal_error", "An unexpected error occurred."));
                }
                catch { /* connection may already be gone */ }
            }
        }));
        return webApplication;
    }
}
