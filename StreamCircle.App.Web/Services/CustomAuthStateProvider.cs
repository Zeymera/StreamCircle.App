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

    public Task SignInAsync(string emailAddress, string firstName, string lastName)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.Email, emailAddress),
            new(ClaimTypes.Name, firstName),
            new(ClaimTypes.Surname, lastName)
        };

        _current = new ClaimsPrincipal(new ClaimsIdentity(claims, "Auth"));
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
