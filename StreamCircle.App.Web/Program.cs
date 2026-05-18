using FluentValidation;
using Microsoft.AspNetCore.DataProtection;
using MudBlazor.Services;
using StreamCircle.App.Web.EndPoints;
using StreamCircle.App.Web.Extensions;
using StreamCircle.App.Web.Models;
using StreamCircle.App.Web.Services;
using StreamCircle.App.Web.Validators;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(o => o.AddServerHeader = false);

builder.AddServiceDefaults();

// ── Data Protection — keys persisted to the shared PostgreSQL database ────
// Connection string comes from Aspire's WithReference(postgres) on the webapp.
// The DataProtectionKeys table is created by the WebApi's Infrastructure migration.
builder.AddNpgsqlDbContext<DataProtectionDbContext>("StreamCircle");
builder.Services.AddDataProtection()
    .PersistKeysToDbContext<DataProtectionDbContext>()
    .SetApplicationName("StreamCircle");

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

app.MapRazorComponents<StreamCircle.App.Web.App>()
    .AddInteractiveServerRenderMode();

app.Run();
