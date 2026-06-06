using StreamCircle.App.WebApi.Services.Abstractions;

namespace StreamCircle.App.WebApi.Filters;

internal sealed class ResolvedUserFilter : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var svc  = context.HttpContext.RequestServices.GetRequiredService<ICurrentUserService>();
        var user = await svc.ResolveAsync(context.HttpContext.RequestAborted);

        if (!user.IsAuthenticated)
            return TypedResults.Unauthorized();

        return await next(context);
    }
}
