using Microsoft.AspNetCore.Mvc;
using StreamCircle.App.Application.Abstractions;
using StreamCircle.App.Contracts.Auths.Requests.Auths;

namespace StreamCircle.App.WebApi.EndPoints.Auths;

internal static class AuthenticationEndpointBuilder
{
    public static void MapAuthenticationEndPoints(this IEndpointRouteBuilder endpoints)
    {
        var routeGroup = endpoints.MapGroup("");

        endpoints.MapPost("/auth/login", async ([FromBody] LoginRequest request, [FromServices] IAuthenticationService authenticationService) =>
        {
            return await authenticationService.LoginAsync(request);
        })
        .WithName("Login")
        .WithTags("Authentication");

        endpoints.MapPost("/auth/refresh", async ([FromBody] RefreshRequest refreshRequest, [FromServices] IAuthenticationService authenticationService) =>
        {
            return await authenticationService.RefreshTokenAsync(refreshRequest);
        })
        .RequireAuthorization()
        .WithName("Refresh")
        .WithTags("Authentication");

        endpoints.MapPost("/auth/logout", async ([FromServices] IAuthenticationService authenticationService) =>
        {
            return await authenticationService.LogoutAsync();
        })
        .RequireAuthorization()
        .WithName("Logout")
        .WithTags("Authentication");
    }

}