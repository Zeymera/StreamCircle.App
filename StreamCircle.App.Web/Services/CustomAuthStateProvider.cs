using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
namespace StreamCircle.App.Web.Services;

internal sealed class CustomAuthStateProvider : AuthenticationStateProvider
{
    private static readonly ClaimsPrincipal Anonymous =
      new(new ClaimsIdentity());

    private ClaimsPrincipal _current = Anonymous;

    public override Task<AuthenticationState> GetAuthenticationStateAsync() =>
        Task.FromResult(new AuthenticationState(_current));

    public Task SignInAsync(string email, string[]? roles = null)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.Name, email),
            new(ClaimTypes.Email, email)
        };
        if (roles != null)
            claims.AddRange(roles.Select(r => new Claim(ClaimTypes.Role, r)));

        _current = new ClaimsPrincipal(new ClaimsIdentity(claims, "FakeAuth"));
        NotifyAuthenticationStateChanged(GetAuthenticationStateAsync());
        return Task.CompletedTask;
    }

    public Task SignOutAsync()
    {
        _current = Anonymous;
        NotifyAuthenticationStateChanged(GetAuthenticationStateAsync());
        return Task.CompletedTask;
    }
}
