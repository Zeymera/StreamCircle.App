using FluentValidation;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.HttpOverrides;
using MudBlazor.Services;
using StreamCircle.App.ServiceDefaults;
using StreamCircle.App.Web.EndPoints;
using StreamCircle.App.Web.Extensions;
using StreamCircle.App.Web.Models;
using StreamCircle.App.Web.Services;
using StreamCircle.App.Web.Shared;
using StreamCircle.App.Web.Validators;

var builder = WebApplication.CreateBuilder(args);


builder.WebHost.ConfigureKestrel(o => o.AddServerHeader = false);

builder.AddServiceDefaults();
builder.AddFileLogging("webapp");
builder.AddGatewayTrust();   // refuses to start without Gateway__SharedSecret (see README, "Gateway trust header")

// /health shows the stack in one JSON: webapp ("self") + API + PostgreSQL (relayed from the API).
var apiBase = builder.Configuration["ApiGateway:BaseUrl"];
builder.Services.AddHealthChecks()
    .AddDownstreamHealthCheck("webapi", apiBase, "/health/live")
    .AddDownstreamHealthCheck("postgres", apiBase, "/health/pg-health");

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

// ── Forwarded headers ─────────────────────────────────────────────────────
// The shared public gateway terminates TLS and forwards X-Forwarded-Proto / X-Forwarded-Host /
// X-Forwarded-For. By default ASP.NET Core only trusts loopback; clearing
// KnownNetworks/KnownProxies lets us trust the gateway container too.
// Safe because the webapp is only reachable through the gateway (no public port) and UseGatewayTrust
// turns away every caller that does not send the gateway's secret before these headers are read.
// Without this, HttpContext.Request.Host stays "webapp:8080" and Blazor's
// NavigationManager.BaseUri returns http://webapp:8080/, which then leaks into
// any Nav.NavigateTo() redirect (e.g. password reset → /culture/set).
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders =
        ForwardedHeaders.XForwardedFor |
        ForwardedHeaders.XForwardedProto |
        ForwardedHeaders.XForwardedHost;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

// ── Localization ──────────────────────────────────────────────────────────
builder.Services.AddLocalization();
// ── Blazor ────────────────────────────────────────────────────────────────
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents(options =>
    {
        // Show real exception details in the browser console during development.
        options.DetailedErrors = builder.Environment.IsDevelopment();
    });

// ── HTTP Client → API ─────────────────────────────────────────────────────
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<UserStateService>();
builder.Services.AddMemoryCache();
builder.Services.AddSingleton<DownloadTicketStore>();
builder.Services.AddScoped<JsService>();
builder.Services.AddScoped<LocalStorageService>();
builder.Services.AddScoped<ApiTokenHandler>();
builder.Services.AddScoped<IApiErrorHandler, ApiErrorHandler>();
builder.Services.AddScoped<IApiErrorLocalizer, ApiErrorLocalizer>();
builder.Services.AddMudServices();

// In dev: Aspire resolves "https+http://webapi" via service discovery.
// In prod Docker: docker-compose sets ApiGateway__BaseUrl to the API's container name (http://sc_streamcircle_webapi:8080).
// The setting keeps its old name; it is the base address of our own API.
var apiUri = new Uri(builder.Configuration["ApiGateway:BaseUrl"] ?? "https+http://webapi");

// The three named clients below call our own API, which refuses calls without the gateway header:
// AddGatewayTrustHeader() sends it (same secret as the API) and stops the client from following redirects,
// so the header can never travel on to another host. Use these clients for the API only.

// "api-transport" is the named client ApiTokenHandler uses to make actual HTTP requests.
// AddHttpClient attaches Aspire's service-discovery handler automatically, which resolves
// the https+http://webapi scheme to the real endpoint address.
builder.Services.AddHttpClient("api-transport", c => c.BaseAddress = apiUri).AddGatewayTrustHeader();

// Bare client for token refresh / logout — no auth handler to avoid circular calls.
builder.Services.AddHttpClient("refresh", c => c.BaseAddress = apiUri).AddGatewayTrustHeader();

// Same, for file downloads/playback: the API redirects those to R2 and the browser must follow that
// redirect itself (this client hands the 302 back), so the bytes never pass through this server.
builder.Services.AddHttpClient("files-no-redirect", c => c.BaseAddress = apiUri).AddGatewayTrustHeader();

// Each typed API client is Scoped (one per Blazor circuit).
// ApiTokenHandler is also Scoped, so it lives in the same circuit scope and can safely
// call AuthenticationStateProvider.GetAuthenticationStateAsync() when needed.
// disposeHandler: false — the Scoped handler is owned by the DI container, not by HttpClient.
builder.Services.SetupApi(apiUri);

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

// Build CSP once at startup so config values are resolved without per-request allocation.
var cdnPublicUrl   = builder.Configuration["AppSettings:CdnPublicUrl"] ?? "https://cdn.streamcircle.app";
var r2AccountId    = builder.Configuration["R2:AccountId"];
var r2Origin       = !string.IsNullOrEmpty(r2AccountId)
    ? $"https://{r2AccountId}.r2.cloudflarestorage.com"
    : "https://*.r2.cloudflarestorage.com";
// In dev, Visual Studio Browser Link, Aspire hot-reload, and the Blazor
// SignalR hub all connect from different localhost ports (e.g. VS Browser Link
// negotiates over http://localhost:53966). Allow all localhost HTTP(S)/WS(S)
// connections only in development.
var devConnectSrc = builder.Environment.IsDevelopment()
    ? " http://localhost:* https://localhost:* ws://localhost:* wss://localhost:*"
    : string.Empty;

var cspHeaderValue =
    "default-src 'self'; " +
    "script-src 'self' 'unsafe-inline' 'unsafe-eval' https://cdn.jsdelivr.net https://www.googletagmanager.com; " +
    "style-src 'self' 'unsafe-inline' https://fonts.googleapis.com https://cdn.jsdelivr.net; " +
    "font-src 'self' https://fonts.gstatic.com; " +
    $"img-src 'self' data: blob: {cdnPublicUrl} https://*.googleusercontent.com; " +
    $"media-src 'self' {cdnPublicUrl}; " +
    $"connect-src 'self' {cdnPublicUrl} {r2Origin}{devConnectSrc}; " +
    "worker-src blob: 'self'; " +
    "object-src 'none'; " +
    "frame-ancestors 'self'; " +
    "base-uri 'self'; " +
    "form-action 'self'";

var app = builder.Build();

// First in the pipeline: a caller that did not come through the public gateway gets 403 and nothing else runs.
app.UseGatewayTrust();

app.SetupExceptionHandler();

// TLS is terminated by the shared public gateway; webapp is HTTP-only inside Docker.
// MUST run before any middleware that reads scheme/host (auth, static files,
// Blazor's NavigationManager) so they see the public URL, not webapp:8080.
app.UseForwardedHeaders();

app.Use(async (ctx, next) =>
{
    // OnStarting runs just before headers are flushed — after Blazor has added its own
    // "Content-Security-Policy: frame-ancestors 'self'" header. Using Set() here removes
    // that duplicate and ensures only our complete CSP is sent.
    ctx.Response.OnStarting(() =>
    {
        ctx.Response.Headers["X-Content-Type-Options"] = "nosniff";
        ctx.Response.Headers["Content-Security-Policy"] = cspHeaderValue;
        return Task.CompletedTask;
    });
    await next();
});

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
app.MapSeoEndpoints();
app.MapShortUrlEndpoints();

app.MapDefaultEndpoints();
app.MapHealthChecks("/health/pg-health", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
{
    Predicate = r => r.Name == "postgres",
    ResponseWriter = Microsoft.Extensions.Hosting.Extensions.WriteHealthResponse
});

app.MapRazorComponents<StreamCircle.App.Web.App>()
    .AddInteractiveServerRenderMode()
    .WithStaticAssets();

app.Run();
