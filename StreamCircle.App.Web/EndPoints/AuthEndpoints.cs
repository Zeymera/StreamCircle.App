using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using StreamCircle.App.Contracts.Auths.Requests;
using StreamCircle.App.Contracts.Auths.Responses;
using StreamCircle.App.Contracts.Users.Requests;
using StreamCircle.App.Web.Extensions;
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
            ApiError? error;
            try
            {
                (response, error) = await api.LoginAsync(username, password);
            }
            catch
            {
                return Results.Redirect("/login?error=server");
            }

            if (response is null)
            {
                if (error?.Code == "email_not_verified")
                    return Results.Redirect($"/verify-email?email={Uri.EscapeDataString(username)}");

                return Results.Redirect($"/login?error={Uri.EscapeDataString(error?.Code ?? "invalid")}");
            }

            await SignInWithResponseAsync(ctx, response);

            var redirect = !string.IsNullOrEmpty(returnUrl)
                           && returnUrl.StartsWith('/', StringComparison.Ordinal)
                           && Uri.IsWellFormedUriString(returnUrl, UriKind.Relative)
                ? returnUrl
                : "/dashboard";

            return Results.Redirect(redirect);
        }).AllowAnonymous();

        auth.MapPost("/register", async (
            HttpContext ctx,
            AuthApiClient api) =>
        {
            var form = ctx.Request.Form;
            var firstName = form["firstName"].ToString().Trim();
            var lastName = form["lastName"].ToString().Trim();
            var email = form["email"].ToString().Trim();
            var password = form["password"].ToString();
            var lang = form["langCode"].ToString();
            var timeZoneId = form["timeZoneId"].ToString();

            if (string.IsNullOrWhiteSpace(firstName) || string.IsNullOrWhiteSpace(lastName)
                || string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
                return Results.Redirect("/register?error=missing");

            try
            {
                var (ok, _) = await api.RegisterAsync(new RegisterRequest(
                    email, password, firstName, lastName,
                    string.IsNullOrWhiteSpace(lang) ? "en" : lang, "Local", timeZoneId));

                if (!ok) return Results.Redirect("/register?error=exists");
            }
            catch
            {
                return Results.Redirect("/register?error=server");
            }

            return Results.Redirect($"/verify-email?email={Uri.EscapeDataString(email)}");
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

            var principal = result.Principal;
            var email = principal?.FindFirst(ClaimTypes.Email)?.Value;

            if (string.IsNullOrEmpty(email))
                return Results.Redirect("/login?error=external");

            // Prefer structured given/family name over the combined display name
            var firstName = principal?.FindFirst(ClaimTypes.GivenName)?.Value;
            var lastName = principal?.FindFirst(ClaimTypes.Surname)?.Value;
            string? displayName;
            if (!string.IsNullOrEmpty(firstName) || !string.IsNullOrEmpty(lastName))
                displayName = $"{firstName} {lastName}".Trim();
            else
                displayName = principal?.FindFirst(ClaimTypes.Name)?.Value;

            // Profile picture — Google sends urn:oid:1.3.6.1.4.1.5923.1.1.1.7,
            // Facebook sends a picture URL under a custom claim type.
            var avatarUrl = principal?.FindFirst("urn:google:picture")?.Value
                         ?? principal?.FindFirst("picture")?.Value
                         ?? principal?.FindFirst("http://schemas.xmlsoap.org/ws/2005/05/identity/claims/uri")?.Value;

            var provider = result.Properties?.Items[".AuthScheme"] ?? "unknown";
            var timeZoneId = "UTC";
            if (ctx.Request.Cookies.Any(k => k.Key == "StreamCircle.UserPreferences"))
            {
                timeZoneId = ctx.Request.Cookies["StreamCircle.UserPreferences"];
            }
            var lang = "en";
            if (ctx.Request.Cookies.Any(k => k.Key == "StreamCircle.Culture"))
            {
                var culteCookieValue = ctx.Request.Cookies["StreamCircle.Culture"];
                //c=tr|uic=tr
                lang = culteCookieValue!.Split("|")[0].Split("=")[1];
            }
            LoginResponse? response;
            try { response = await api.ExternalLoginAsync(provider, email, displayName, avatarUrl, lang, timeZoneId); }
            catch { return Results.Redirect("/login?error=server"); }

            if (response is null)
                return Results.Redirect("/login?error=server");

            await ctx.SignOutAsync(ExternalScheme.Name);
            await SignInWithResponseAsync(ctx, response);

            var redirect = !string.IsNullOrEmpty(returnUrl)
                           && returnUrl.StartsWith('/', StringComparison.Ordinal)
                           && Uri.IsWellFormedUriString(returnUrl, UriKind.Relative)
                ? returnUrl : "/dashboard";
            return Results.Redirect(redirect);
        }).AllowAnonymous();

        auth.MapGet("/signout", async (HttpContext ctx, IHttpClientFactory clientFactory) =>
        {
            var refreshToken = ctx.User.FindFirst("refresh_token")?.Value;
            if (!string.IsNullOrEmpty(refreshToken))
            {
                // Use the dedicated refresh client (no AuthTokenHandler) to reach the logout endpoint
                var client = clientFactory.CreateClient("refresh");
                await client.PostAsJsonAsync("/api/auth/logout", new LogoutRequest(refreshToken));
            }

            await ctx.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            if (ctx.Request.Cookies.Any(k => k.Key == "StreamCircle.UserPreferences"))
            {
                ctx.Response.Cookies.Delete("StreamCircle.UserPreferences");
            }
            if (ctx.Request.Cookies.Any(k => k.Key == "StreamCircle.Culture"))
            {
                ctx.Response.Cookies.Delete("StreamCircle.Culture");
            }
            return Results.Redirect("/login");
        }).AllowAnonymous();

        // GDPR right-to-erasure: hard-delete the user. Requires a confirm
        // field == "DELETE" so a random POST can't wipe an account.
        auth.MapPost("/profile/delete-account", async (HttpContext ctx, IHttpClientFactory clientFactory) =>
        {
            var form = await ctx.Request.ReadFormAsync();
            var confirm = form["confirm"].ToString();
            if (!string.Equals(confirm, "DELETE", StringComparison.Ordinal))
                return Results.Redirect("/profile?error=confirm-missing");

            var jwt = ctx.User.FindFirst("jwt")?.Value;
            if (string.IsNullOrEmpty(jwt))
                return Results.Redirect("/login");

            using var req = new HttpRequestMessage(HttpMethod.Delete,
                new Uri("/api/users/me", UriKind.Relative));
            req.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", jwt);

            var client = clientFactory.CreateClient("refresh");
            var response = await client.SendAsync(req);
            if (!response.IsSuccessStatusCode)
                return Results.Redirect("/profile?error=delete-failed");

            await ctx.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return Results.Redirect("/?deleted=true");
        }).RequireAuthorization();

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
            new("is_admin",      response.IsAdmin ? "true" : "false"),
        };
        if (!string.IsNullOrWhiteSpace(response.TimeZoneId))
            claims.Add(new("time_zone_id", response.TimeZoneId));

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
