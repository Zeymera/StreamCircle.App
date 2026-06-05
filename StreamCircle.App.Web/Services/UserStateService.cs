using System.Security.Claims;

namespace StreamCircle.App.Web.Services;

// Scoped — one per Blazor circuit.
// A component (MainLayout) calls Initialize() after reading auth state the correct way.
// ApiTokenHandler then reads tokens from here — never calling GetAuthenticationStateAsync itself.
internal sealed class UserStateService
{
    public string? Jwt          { get; private set; }
    public string? RefreshToken { get; private set; }
    public string? TimeZoneId   { get; private set; }

    public void Initialize(ClaimsPrincipal user)
    {
        Jwt          = user.FindFirst("jwt")?.Value;
        RefreshToken = user.FindFirst("refresh_token")?.Value;
        TimeZoneId   = user.FindFirst("time_zone_id")?.Value;
    }

    public void Update(string jwt, string refreshToken)
    {
        Jwt          = jwt;
        RefreshToken = refreshToken;
    }

    public void Clear()
    {
        Jwt          = null;
        RefreshToken = null;
        TimeZoneId   = null;
    }
}