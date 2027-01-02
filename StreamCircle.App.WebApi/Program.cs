using Azure.Communication.Email;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;
using StreamCircle.App.Domain.AppSettings;
using StreamCircle.App.Infrastructure;
using StreamCircle.App.Infrastructure.Abstractions;
using StreamCircle.App.ServiceDefaults;
using StreamCircle.App.WebApi.EndPoints.Auths;
using StreamCircle.App.WebApi.EndPoints.Contacts;
using StreamCircle.App.WebApi.EndPoints.Dashboard;
using StreamCircle.App.WebApi.EndPoints.Events;
using StreamCircle.App.WebApi.EndPoints.Gallery;
using StreamCircle.App.WebApi.EndPoints.Payments;
using StreamCircle.App.WebApi.EndPoints.ShortUrls;
using StreamCircle.App.WebApi.EndPoints.Streams.Users;
using StreamCircle.App.WebApi.Extensions;
using StreamCircle.App.WebApi.Services;
using StreamCircle.App.WebApi.Services.Abstractions;
using StreamCircle.App.WebApi.Services.Emails;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.ConfigureKestrel(k =>
{
    k.AddServerHeader = false;
    k.Limits.MaxRequestBodySize = 800L * 1024 * 1024;
});


builder.AddServiceDefaults();
//builder.AddFileLogging("webapi");
builder.AddGatewayTrust();   // refuses to start without Gateway__SharedSecret (see README, "Gateway trust header")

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
    .Validate(options => !string.IsNullOrWhiteSpace(options.ConnectionString), "Connection string cannot be empty.")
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
    .AddCheck<DatabaseHealthCheck>("postgres", tags: ["ready"])
    .AddCheck<WebAppHealthCheck>("webapp", tags: ["ready"]);

var acsConnectionString = builder.Configuration["Acs:ConnectionString"];
if (!string.IsNullOrWhiteSpace(acsConnectionString))
    builder.Services.AddSingleton(new EmailClient(acsConnectionString));
builder.Services.AddTransient<IOutboundEmailSender, AcsOutboundEmailSender>();
builder.Services.AddTransient<IEmailService, OutboxEmailService>();
builder.Services.AddHostedService<EmailOutboxProcessorService>();
builder.Services.AddHostedService<ArchiveReminderService>();

// ── Ollama AI Cover ───────────────────────────────────────────────────────
// CommunityToolkit.Aspire.Hosting.Ollama / docker-compose inject:
//   OLLAMA_QWEN3_URI   = http://host:port
//   OLLAMA_QWEN3_MODEL = qwen3:1.7b
var ollamaBaseUrl = builder.Configuration["OLLAMA_QWEN3_URI"] ?? "http://localhost:11434";

builder.Services.AddHttpClient<IOllamaCoverService, OllamaCoverService>(client =>
{
    client.BaseAddress = new Uri(ollamaBaseUrl);
    client.Timeout     = TimeSpan.FromSeconds(120);
});

builder.Services.AddScoped<ICurrentUserService, CurrentUserService>();
builder.Services.AddScoped<IUploadSettingsService, UploadSettingsService>();
builder.Services.AddSingleton<JwtTokenService>();
builder.Services.AddScoped<IUserService, UserService>();
// Dev:  Aspire injects AppSettings__ShortUrlBase = webapp's real HTTPS endpoint (see AppHost.cs).
// Prod: Set AppSettings__ShortUrlBase = https://stream.app via environment variable / Key Vault.
var shortUrlBase = (builder.Configuration["AppSettings:ShortUrlBase"] ?? "https://stream.app").TrimEnd('/');

builder.Services.AddScoped<IUrlShorterService>(_ =>
    new UrlShorterService(shortUrlBase));
builder.Services.AddScoped<IQrCodeGeneratorService, QrCodeGeneratorService>();
builder.Services.AddSingleton<IPerceptualHashService, SkiaPerceptualHashService>();
builder.Services.AddSingleton<IThumbnailService, ThumbnailService>();
builder.Services.AddSingleton<IVideoThumbnailService, VideoThumbnailService>();
builder.Services.AddSingleton<IThumbnailJobQueue, ThumbnailJobQueue>();
builder.Services.AddHostedService<ThumbnailProcessorService>();

// ── Stripe ────────────────────────────────────────────────────────────────
builder.Services.Configure<StripeOptions>(builder.Configuration.GetSection("Stripe"));

// ── Cloudflare R2 Storage (S3-compatible) ────────────────────────────────
builder.Services.Configure<R2Options>(builder.Configuration.GetSection("R2"));
builder.Services.AddSingleton<IFileStorageService, R2FileStorageService>();

// Allow large multipart uploads (images up to 50 MB, videos up to 750 MB per file)
builder.Services.Configure<Microsoft.AspNetCore.Http.Features.FormOptions>(o =>
{
    o.MultipartBodyLengthLimit = 750L * 1024 * 1024;
});

builder.Services.AddCors();
builder.Services.ConfigureOptions<ConfigureCorsOptions>();



builder.Services.InstallRateLimiter();

builder.Services.AddAuthorization();
builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultScheme = JwtBearerDefaults.AuthenticationScheme;
}).AddJwtBearer();

builder.Services.ConfigureOptions<ConfigureJwtBearerOptions>();

var app = builder.Build();

// First in the pipeline: a caller that did not come through the public gateway gets 403 and nothing else runs.
app.UseGatewayTrust();

try
{
    using var scope = app.Services.CreateScope();
    // Migrations need DDL rights: use the migrator connection when configured, else the app connection.
    var migratorConnectionString = builder.Configuration.GetConnectionString("StreamCircleMigrator");
    using var migratorContext = string.IsNullOrWhiteSpace(migratorConnectionString)
        ? null
        : DependencyInjectionService.CreateMigratorContext(scope.ServiceProvider, migratorConnectionString);
    var appDbContext = migratorContext ?? scope.ServiceProvider.GetRequiredService<AppDbContext>();
    var crypto = scope.ServiceProvider.GetRequiredService<IEmailCryptoService>();
    var migrationLogger = scope.ServiceProvider.GetRequiredService<ILogger<DatabaseMigrationService>>();
    await new DatabaseMigrationService(appDbContext, crypto, builder.Configuration, migrationLogger).MigrateAsync();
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
// PostgreSQL-only health: /health/pg-health
app.MapHealthChecks("/health/pg-health", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
{
    Predicate = r => r.Name == "postgres",
    ResponseWriter = Extensions.WriteHealthResponse
});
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




