using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Resend;
using Microsoft.Extensions.Options;
using StreamCircle.App.Domain.AppSettings;
using StreamCircle.App.Infrastructure;
using StreamCircle.App.WebApi.EndPoints.Auths;
using StreamCircle.App.WebApi.EndPoints.Contacts;
using StreamCircle.App.WebApi.EndPoints.Dashboard;
using StreamCircle.App.WebApi.EndPoints.Events;
using StreamCircle.App.WebApi.EndPoints.Gallery;
using StreamCircle.App.WebApi.EndPoints.Payments;
using StreamCircle.App.WebApi.EndPoints.ShortUrls;
using StreamCircle.App.WebApi.EndPoints.Users;
using StreamCircle.App.WebApi.Extensions;
using StreamCircle.App.WebApi.Services;
using StreamCircle.App.WebApi.Services.Abstractions;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.ConfigureKestrel(k =>
{
    k.AddServerHeader = false;
    k.Limits.MaxRequestBodySize = 600L * 1024 * 1024;
});
builder.AddServiceDefaults();
builder.AddFileLogging("webapi");

builder.Services.AddOpenApi();

builder.Services.AddOptions<JwtSecurityTokenOption>()
    .Bind(builder.Configuration.GetSection("JwtSetting"))    
    .Validate(options =>
    {
        if (string.IsNullOrWhiteSpace(options.SigningKey))
            throw new OptionsValidationException(
                nameof(JwtSecurityTokenOption), typeof(JwtSecurityTokenOption),
                ["SigningKey cannot be empty."]);

        if (options.SigningKey.Length < 32)
            throw new OptionsValidationException(
                nameof(JwtSecurityTokenOption), typeof(JwtSecurityTokenOption),
                ["SigningKey must be at least 32 characters."]);

        if (string.IsNullOrWhiteSpace(options.Issuer))
            throw new OptionsValidationException(
                nameof(JwtSecurityTokenOption), typeof(JwtSecurityTokenOption),
                ["Issuer cannot be empty."]);

        if (string.IsNullOrWhiteSpace(options.Audience))
            throw new OptionsValidationException(
                nameof(JwtSecurityTokenOption), typeof(JwtSecurityTokenOption),
                ["Audience cannot be empty."]);

        return true;
    })
    .ValidateOnStart();


builder.Services.AddOptions<DatabaseConnectionStringOption>()
    .Configure(options =>
    {
        options.ConnectionString = builder.Configuration.GetConnectionString("StreamCircle")!;
    })
    .Validate(options => !string.IsNullOrWhiteSpace(options.ConnectionString),"Connection string cannot be empty.")
    .ValidateOnStart();


builder.Services.AddOptions<AllowedOriginOption>()
    .Bind(builder.Configuration.GetSection("Cors"))
    .Validate(
        options => builder.Environment.IsDevelopment() || options.AllowedOrigins.Count > 0,
        "Cors:AllowedOrigins must be configured in production.")
    .ValidateOnStart();


builder.Services.AddMemoryCache();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddHttpContextAccessor();
builder.Services.SetupValidators();
builder.Services.InstallInfrastructure();
builder.Services.AddHostedService<EventActivationService>();
builder.Services.AddHealthChecks()
    .AddCheck<DatabaseHealthCheck>("database", tags: ["ready"]);

builder.Services.AddResend(opts =>
    opts.ApiToken = builder.Configuration["Resend:ApiKey"] ?? "");
builder.Services.AddTransient<IEmailService, OutboxEmailService>();
builder.Services.AddHostedService<EmailOutboxProcessorService>();
builder.Services.AddHostedService<ArchiveReminderService>();

// ── Ollama AI Cover ───────────────────────────────────────────────────────
builder.Services.Configure<OllamaOptions>(builder.Configuration.GetSection("Ollama"));
builder.Services.AddHttpClient<IOllamaCoverService, OllamaCoverService>(client =>
{    
    var baseUrl = builder.Configuration["OLLAMA_URI"];
    client.BaseAddress = new Uri(baseUrl!);
    client.Timeout     = TimeSpan.FromSeconds(120);
});
builder.Services.AddScoped<ICurrentUserService, CurrentUserService>();
builder.Services.AddSingleton<JwtTokenService>();
builder.Services.AddScoped<IUserService, UserService>();
// Dev:  Aspire injects AppSettings__ShortUrlBase = webapp's real HTTPS endpoint (see AppHost.cs).
// Prod: Set AppSettings__ShortUrlBase = https://stream.app via environment variable / Key Vault.
var shortUrlBase = (builder.Configuration["AppSettings:ShortUrlBase"] ?? "https://stream.app").TrimEnd('/');

builder.Services.AddScoped<IUrlShorterService>(sp =>
    new UrlShorterService(sp.GetRequiredService<ICurrentUserService>(), shortUrlBase));
builder.Services.AddScoped<IQrCodeGeneratorService, QrCodeGeneratorService>();
builder.Services.AddSingleton<IThumbnailService, ThumbnailService>();
builder.Services.AddSingleton<IPerceptualHashService, SkiaPerceptualHashService>();

// ── Stripe ────────────────────────────────────────────────────────────────
builder.Services.Configure<StripeOptions>(builder.Configuration.GetSection("Stripe"));

// ── Cloudflare R2 Storage (S3-compatible) ────────────────────────────────
builder.Services.Configure<R2Options>(builder.Configuration.GetSection("R2"));
builder.Services.AddSingleton<IFileStorageService, R2FileStorageService>();

// Allow large multipart uploads (images up to 50 MB, videos up to 500 MB per file)
builder.Services.Configure<Microsoft.AspNetCore.Http.Features.FormOptions>(o =>
{
    o.MultipartBodyLengthLimit = 500L * 1024 * 1024;
});

builder.Services.AddCors();
builder.Services.ConfigureOptions<ConfigureCorsOptions>();

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    // Per-IP sliding window: max 10 login attempts per minute.
    options.AddPolicy("login", ctx =>
        RateLimitPartition.GetSlidingWindowLimiter(
            partitionKey: ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new SlidingWindowRateLimiterOptions
            {
                Window            = TimeSpan.FromMinutes(1),
                SegmentsPerWindow = 2,
                PermitLimit       = 10,
                QueueLimit        = 0,
            }));

    // Per-IP sliding window: max 5 forgot-password requests per 15 minutes.
    options.AddPolicy("forgot-password", ctx =>
        RateLimitPartition.GetSlidingWindowLimiter(
            partitionKey: ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new SlidingWindowRateLimiterOptions
            {
                Window            = TimeSpan.FromMinutes(15),
                SegmentsPerWindow = 3,
                PermitLimit       = 5,
                QueueLimit        = 0,
            }));
});

builder.Services.AddAuthorization();
builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultScheme = JwtBearerDefaults.AuthenticationScheme;
}).AddJwtBearer();

builder.Services.ConfigureOptions<ConfigureJwtBearerOptions>();

var app = builder.Build();

try
{
    using var scope = app.Services.CreateScope();
    var appDbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    var migrationLogger = scope.ServiceProvider.GetRequiredService<ILogger<DatabaseMigrationService>>();
    await new DatabaseMigrationService(appDbContext, builder.Configuration, migrationLogger).MigrateAsync();
}
catch (Exception ex)
{
    app.Logger.LogError(ex, "Migration failed — continuing startup.");
}
app.SetupExceptionHandler();
app.UseCors(app.Environment.IsDevelopment()
    ? ConfigureCorsOptions.DevPolicy
    : ConfigureCorsOptions.PrdPolicy);
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();    
}
app.MapDefaultEndpoints();
app.MapAuthenticationEndPoints();
app.MapDashboardEndPoints();
app.MapUserEndPoints();
app.MapEventEndPoints();
app.MapStreamEndPoints();
app.MapShortUrlEndPoints();
app.MapPaymentEndPoints();
app.MapGalleryEndPoints();
app.MapContactEndPoints();

// HTTPS redirect only for external (production) traffic.
// In dev, the webapp calls webapi directly over HTTP (no CRL-check delays on Windows).
if (!app.Environment.IsDevelopment())
    app.UseHttpsRedirection();

await app.RunAsync();




