using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http.Extensions;

namespace StreamCircle.App.Web.Extensions;

internal static class AuthExtension
{
    public static IServiceCollection SetupAuth(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
     .AddCookie(options =>
     {
         options.LoginPath = "/login";
         options.LogoutPath = "/logout";
         options.AccessDeniedPath = "/login";
         // Cookie lifetime matches refresh token; JWT inside it is 15 min and refreshed transparently
         options.ExpireTimeSpan = TimeSpan.FromDays(7);
         options.SlidingExpiration = false;
         options.Cookie.Name = "StreamCircle.Session";
         options.Cookie.HttpOnly = true;
         options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
         // Lax (not Strict): top-level GET redirects back from external sites (e.g. Stripe
         // Checkout's success/cancel return) must still carry this cookie, or the user
         // lands on /events looking signed-out and gets bounced to /login.
         options.Cookie.SameSite = SameSiteMode.Lax;

     })
     // Temporary cookie that holds external OAuth claims until we exchange them for our session
     .AddCookie("ExternalCookies", options =>
     {
         options.Cookie.Name = "StreamCircle.External";
         options.Cookie.HttpOnly = true;
         options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
         options.ExpireTimeSpan = TimeSpan.FromMinutes(10);
     });

        var googleClientId = configuration["Auth:Google:ClientId"];
        var googleClientSecret = configuration["Auth:Google:ClientSecret"];
        if (!string.IsNullOrWhiteSpace(googleClientId) && !string.IsNullOrWhiteSpace(googleClientSecret))
        {
            services.AddAuthentication()
                .AddGoogle("Google", options =>
                {
                    options.SignInScheme = "ExternalCookies";
                    options.ClientId     = googleClientId;
                    options.ClientSecret = googleClientSecret;
                    // Explicitly pull the picture URL from Google's user-info JSON
                    // and add it as a "picture" claim so AuthEndpoints can forward it to the API.
                    options.Events.OnCreatingTicket = ctx =>
                    {
                        if (ctx.User.TryGetProperty("picture", out var pic))
                        {
                            var url = pic.GetString();
                            if (!string.IsNullOrEmpty(url))
                                ctx.Identity?.AddClaim(
                                    new System.Security.Claims.Claim("picture", url));
                        }
                        return Task.CompletedTask;
                    };
                    options.Events.OnRedirectToAuthorizationEndpoint = ctx =>
                    {
                        var httpReq = ctx.HttpContext.Request;
                        Console.WriteLine($"Request Display URL: {httpReq.GetDisplayUrl()}, Encoded Url: {httpReq.GetEncodedUrl()}");                        
                        Console.WriteLine($"Google redirection is starting: {ctx.RedirectUri}");
                        ctx.Response.Redirect(ctx.RedirectUri);
                        Console.WriteLine($"Google redirection was completed: {ctx.RedirectUri}");
                        return Task.CompletedTask;
                    };

                    options.Events.OnRemoteFailure = ctx =>
                    {
                        Console.WriteLine("Google authentication failed.");
                        Console.WriteLine($"Error: {ctx.Failure}");
                        ctx.HandleResponse();
                        ctx.Response.Redirect("/login?error=external_failure");
                        return Task.CompletedTask;
                    };
                });
        }

        // ── Facebook OAuth (only when credentials are configured) ─────────────────
        var facebookAppId = configuration["Auth:Facebook:AppId"];
        var facebookAppSecret = configuration["Auth:Facebook:AppSecret"];
        if (!string.IsNullOrWhiteSpace(facebookAppId) && !string.IsNullOrWhiteSpace(facebookAppSecret))
        {
            services.AddAuthentication()
                .AddFacebook("Facebook", options =>
                {
                    options.SignInScheme = "ExternalCookies";
                    options.AppId     = facebookAppId;
                    options.AppSecret = facebookAppSecret;
                    options.Fields.Add("picture");
                    options.Events.OnCreatingTicket = ctx =>
                    {
                        // Facebook nests picture under data.url
                        if (ctx.User.TryGetProperty("picture", out var picProp)
                            && picProp.TryGetProperty("data", out var data)
                            && data.TryGetProperty("url", out var urlProp))
                        {
                            var url = urlProp.GetString();
                            if (!string.IsNullOrEmpty(url))
                                ctx.Identity?.AddClaim(
                                    new System.Security.Claims.Claim("picture", url));
                        }
                        return Task.CompletedTask;
                    };
                });
        }

        services.AddAuthorization();
        return services;
    }
}