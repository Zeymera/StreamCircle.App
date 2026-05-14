using FluentValidation;
using Microsoft.AspNetCore.Authentication.Cookies;
using MudBlazor.Services;
using StreamCircle.App.Web.EndPoints;
using StreamCircle.App.Web.Extensions;
using StreamCircle.App.Web.Models;
using StreamCircle.App.Web.Services;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(o => o.AddServerHeader = false);


builder.AddServiceDefaults();
// ── Cookie Authentication ──────────────────────────────────────────────────
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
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
        options.Cookie.SameSite = SameSiteMode.Strict;
    })
    // Temporary cookie that holds external OAuth claims until we exchange them for our session
    .AddCookie("ExternalCookies", options =>
    {
        options.Cookie.Name = "StreamCircle.external";
        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        options.ExpireTimeSpan = TimeSpan.FromMinutes(10);
    });

// ── Google OAuth (only when credentials are configured) ───────────────────
var googleClientId     = builder.Configuration["Auth:Google:ClientId"];
var googleClientSecret = builder.Configuration["Auth:Google:ClientSecret"];
if (!string.IsNullOrWhiteSpace(googleClientId) && !string.IsNullOrWhiteSpace(googleClientSecret))
{
    builder.Services.AddAuthentication()
        .AddGoogle("Google", options =>
        {
            options.SignInScheme = "ExternalCookies";
            options.ClientId     = googleClientId;
            options.ClientSecret = googleClientSecret;
        });
}

// ── Facebook OAuth (only when credentials are configured) ─────────────────
var facebookAppId     = builder.Configuration["Auth:Facebook:AppId"];
var facebookAppSecret = builder.Configuration["Auth:Facebook:AppSecret"];
if (!string.IsNullOrWhiteSpace(facebookAppId) && !string.IsNullOrWhiteSpace(facebookAppSecret))
{
    builder.Services.AddAuthentication()
        .AddFacebook("Facebook", options =>
        {
            options.SignInScheme = "ExternalCookies";
            options.AppId     = facebookAppId;
            options.AppSecret = facebookAppSecret;
        });
}

builder.Services.AddAuthorization();

// ── Localization ──────────────────────────────────────────────────────────
builder.Services.AddLocalization();

// ── Blazor ────────────────────────────────────────────────────────────────
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents(options =>
    {
        // Show real exception details in the browser console during development.
        options.DetailedErrors = builder.Environment.IsDevelopment();
    });

// ── HTTP Client → API Gateway ─────────────────────────────────────────────
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<UserStateService>();
builder.Services.AddScoped<ApiTokenHandler>();
builder.Services.AddMudServices();

var gatewayUri = new Uri("https+http://webapi");

// "api-transport" is the named client ApiTokenHandler uses to make actual HTTP requests.
// AddHttpClient attaches Aspire's service-discovery handler automatically, which resolves
// the https+http://webapi scheme to the real endpoint address.
builder.Services.AddHttpClient("api-transport", c => c.BaseAddress = gatewayUri);

// Bare client for token refresh / logout — no auth handler to avoid circular calls.
builder.Services.AddHttpClient("refresh", c => c.BaseAddress = gatewayUri);

// Each typed API client is Scoped (one per Blazor circuit).
// ApiTokenHandler is also Scoped, so it lives in the same circuit scope and can safely
// call AuthenticationStateProvider.GetAuthenticationStateAsync() when needed.
// disposeHandler: false — the Scoped handler is owned by the DI container, not by HttpClient.
HttpClient CreateApiClient(IServiceProvider sp) =>
    new(sp.GetRequiredService<ApiTokenHandler>(), 
    disposeHandler: false) { BaseAddress = gatewayUri };

builder.Services.AddScoped(sp => new AuthApiClient(CreateApiClient(sp)));
builder.Services.AddScoped(sp => new DashboardApiClient(CreateApiClient(sp)));
builder.Services.AddScoped(sp => new UserProfileApiClient(CreateApiClient(sp)));
builder.Services.AddScoped(sp => new EventApiClient(CreateApiClient(sp)));

// ── Antiforgery (for SSR forms) ───────────────────────────────────────────
builder.Services.AddAntiforgery(o => o.Cookie.Name = "StreamCircle.Antiforgery");

// ── FluentValidation (Web form validators) ────────────────────────────────
builder.Services.AddScoped<IValidator<RegisterFormModel>, StreamCircle.App.Web.Validators.RegisterFormValidator>();

var app = builder.Build();

app.SetupExceptionHandler();

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseStaticFiles();
app.UseAntiforgery();

// ── Request Localization — reads StreamCircle.Culture cookie ─────────────

app.SetupLocalization();
app.UseAuthentication();
app.UseAuthorization();

app.MapAuthEndpoints();
app.MapContactEndpoints();
app.MapCultureEndpoints();

app.MapDefaultEndpoints();

app.MapRazorComponents<StreamCircle.App.Web.App>()
    .AddInteractiveServerRenderMode();

app.Run();
