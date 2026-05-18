using FluentValidation;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using MudBlazor.Services;
using StreamCircle.App.Web.EndPoints;
using StreamCircle.App.Web.Extensions;
using StreamCircle.App.Web.Models;
using StreamCircle.App.Web.Services;
using StreamCircle.App.Web.Validators;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(o => o.AddServerHeader = false);

builder.AddServiceDefaults();

// ── Data Protection ───────────────────────────────────────────────────────
// Production: DataProtection:Key env var (64-byte base64) → fixed key works
//             across container restarts and multiple machines.
// Dev:        Key not set → ASP.NET Core default (user-profile key ring).
var dp = builder.Services.AddDataProtection().SetApplicationName("StreamCircle");
var dpKey = builder.Configuration["DataProtection:Key"];
if (!string.IsNullOrEmpty(dpKey))
{
    builder.Services.Configure<KeyManagementOptions>(opts =>
        opts.XmlRepository = new FixedKeyXmlRepository(dpKey));
    dp.DisableAutomaticKeyGeneration();
}

builder.Services.SetupAuth(builder.Configuration);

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
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<UserStateService>();
builder.Services.AddScoped<ApiTokenHandler>();
builder.Services.AddMudServices();

// In dev: Aspire resolves "https+http://webapi" via service discovery.
// In prod Docker: set ApiGateway__BaseUrl=http://webapi:8080 environment variable.
var gatewayUri = new Uri(builder.Configuration["ApiGateway:BaseUrl"] ?? "https+http://webapi");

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
builder.Services.SetupApi(gatewayUri);

// ── Antiforgery (for SSR forms) ───────────────────────────────────────────
builder.Services.AddAntiforgery(o =>
{
    o.Cookie.Name       = "StreamCircle.Antiforgery";
    o.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    o.Cookie.SameSite   = SameSiteMode.Strict;
    o.Cookie.HttpOnly   = false;  // must be readable by blazor.web.js for enhanced navigation
});

// ── FluentValidation (Web form validators) ────────────────────────────────
builder.Services.AddScoped<IValidator<RegisterFormModel>, RegisterFormValidator>();

var app = builder.Build();

app.SetupExceptionHandler();

// TLS is terminated by the YARP gateway; webapp is HTTP-only inside Docker.

// UseStaticFiles serves wwwroot/ (including _framework/blazor.web.js which
// dotnet publish copies there). MapStaticAssets alone only registers the
// fingerprinted URL in Release, so the plain /_framework/blazor.web.js 404s.
app.UseStaticFiles();

app.UseAntiforgery();

// ── Request Localization — reads StreamCircle.Culture cookie ─────────────

app.SetupLocalization();
app.UseAuthentication();
app.UseAuthorization();

app.MapAuthEndpoints();
app.MapContactEndpoints();
app.MapCultureEndpoints();
app.MapFileProxyEndpoints();
app.MapShortUrlEndpoints();

app.MapDefaultEndpoints();

// MapStaticAssets serves fingerprinted/compressed project assets (CSS, JS).
app.MapStaticAssets();

app.MapRazorComponents<StreamCircle.App.Web.App>()
    .AddInteractiveServerRenderMode();

app.Run();
