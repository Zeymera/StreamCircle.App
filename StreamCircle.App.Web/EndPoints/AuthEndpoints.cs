using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using StreamCircle.App.Contracts.Auths.Requests;
using StreamCircle.App.Contracts.Auths.Responses;
using StreamCircle.App.Contracts.Users.Requests;
using StreamCircle.App.Web.Services;
using System.Security.Claims;

// External OAuth cookie scheme name — only lives long enough to transfer claims to our session
namespace StreamCircle.App.Web.EndPoints;
file static class ExternalScheme { public const string Name = "ExternalCookies"; }

internal static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var auth = app.MapGroup("/auth");

        auth.MapPost("/signin", async (
            HttpContext ctx,
            AuthApiClient api,
            string? returnUrl) =>
        {
            var form = ctx.Request.Form;
            var username = form["username"].ToString().Trim();
            var password = form["password"].ToString();

            if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
                return Results.Redirect("/login?error=missing");

            LoginResponse? response;
            try
            {
                response = await api.LoginAsync(username, password);
            }
            catch
            {
                return Results.Redirect("/login?error=server");
            }

            if (response is null)
                return Results.Redirect("/login?error=invalid");

            await SignInWithResponseAsync(ctx, response);

            var redirect = !string.IsNullOrEmpty(returnUrl) && Uri.IsWellFormedUriString(returnUrl, UriKind.Relative)
                ? returnUrl
                : "/dashboard";

            return Results.Redirect(redirect);
        }).AllowAnonymous().DisableAntiforgery();

        auth.MapPost("/register", async (
            HttpContext ctx,
            AuthApiClient api) =>
        {
            var form = ctx.Request.Form;
            var firstName   = form["firstName"].ToString().Trim();
            var lastName    = form["lastName"].ToString().Trim();
            var email       = form["email"].ToString().Trim();
            var password    = form["password"].ToString();
            var phone       = form["phoneNumber"].ToString().Trim();
            var lang        = form["langCode"].ToString();

            if (string.IsNullOrWhiteSpace(firstName) || string.IsNullOrWhiteSpace(lastName)
                || string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
                return Results.Redirect("/register?error=missing");

            try
            {
                var ok = await api.RegisterAsync(new RegisterRequest(
                    email, password, firstName, lastName,
                    string.IsNullOrWhiteSpace(phone) ? null : phone,
                    string.IsNullOrWhiteSpace(lang) ? "en" : lang));

                if (!ok) return Results.Redirect("/register?error=exists");
            }
            catch
            {
                return Results.Redirect("/register?error=server");
            }

            return Results.Redirect("/login?registered=true");
        }).AllowAnonymous().DisableAntiforgery();

        // ── Social / OAuth ─────────────────────────────────────────────────────
        auth.MapGet("/external/{provider}", (string provider, string? returnUrl, HttpContext ctx) =>
        {
            var props = new AuthenticationProperties
            {
                RedirectUri = $"/auth/external/callback?returnUrl={Uri.EscapeDataString(returnUrl ?? "/")}"
            };
            return Results.Challenge(props, [provider]);
        }).AllowAnonymous();

        auth.MapGet("/external/callback", async (HttpContext ctx, AuthApiClient api, string? returnUrl) =>
        {
            var result = await ctx.AuthenticateAsync(ExternalScheme.Name);
            if (!result.Succeeded)
                return Results.Redirect("/login?error=external");

            var email = result.Principal?.FindFirst(ClaimTypes.Email)?.Value;
            var name  = result.Principal?.FindFirst(ClaimTypes.Name)?.Value;

            if (string.IsNullOrEmpty(email))
                return Results.Redirect("/login?error=external");

            var provider = result.Properties?.Items[".AuthScheme"] ?? "unknown";

            LoginResponse? response;
            try { response = await api.ExternalLoginAsync(provider, email, name); }
            catch { return Results.Redirect("/login?error=server"); }

            if (response is null)
                return Results.Redirect("/login?error=server");

            await ctx.SignOutAsync(ExternalScheme.Name);
            await SignInWithResponseAsync(ctx, response);

            var redirect = !string.IsNullOrEmpty(returnUrl) && Uri.IsWellFormedUriString(returnUrl, UriKind.Relative)
                ? returnUrl : "/";
            return Results.Redirect(redirect);
        }).AllowAnonymous();

        auth.MapGet("/signout", async (HttpContext ctx, IHttpClientFactory clientFactory) =>
        {
            var refreshToken = ctx.User.FindFirst("refresh_token")?.Value;
            if (!string.IsNullOrEmpty(refreshToken))
            {
                // Use the dedicated refresh client (no AuthTokenHandler) to reach the logout endpoint
                var client = clientFactory.CreateClient("refresh");
                await client.PostAsJsonAsync("/api/auth/logout",
                    new LogoutRequest(refreshToken));
            }

            await ctx.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return Results.Redirect("/login");
        }).AllowAnonymous();

        return app;
    }

    internal static async Task SignInWithResponseAsync(HttpContext ctx, LoginResponse response)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.Name, response.EmailAddress),
            new("display_name",  response.DisplayName),
            new("jwt",           response.Token),
            new("refresh_token", response.RefreshToken),
        };

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        var principal = new ClaimsPrincipal(identity);

        await ctx.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            principal,
            new AuthenticationProperties
            {
                IsPersistent = true,
                ExpiresUtc   = DateTimeOffset.UtcNow.AddDays(7),
            });
    }
}
