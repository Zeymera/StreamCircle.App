using Azure.Communication.Email;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;
using Resend;
using StreamCircle.App.Domain.AppSettings;
using StreamCircle.App.Infrastructure;
using StreamCircle.App.Infrastructure.Abstractions;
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
    .AddCheck<DatabaseHealthCheck>("postgres", tags: ["ready"])
    .AddCheck<WebAppHealthCheck>("webapp", tags: ["ready"]);

// ── Email transport ──────────────────────────────────────────────────────
// Email:Provider selects which transport the outbox processor uses to
// actually deliver mail; both are registered so switching is a config change,
// not a deploy. Defaults to "Resend" — the ACS migration flips this once the
// ACS domain/connection string is verified in each environment.
builder.Services.AddResend(opts =>
    opts.ApiToken = builder.Configuration["Resend:ApiKey"] ?? "");

var acsConnectionString = builder.Configuration["Acs:ConnectionString"];
if (!string.IsNullOrWhiteSpace(acsConnectionString))
    builder.Services.AddSingleton(new EmailClient(acsConnectionString));

var emailProvider = builder.Configuration["Email:Provider"] ?? "Resend";
if (string.Equals(emailProvider, "Acs", StringComparison.OrdinalIgnoreCase))
{
    if (string.IsNullOrWhiteSpace(acsConnectionString))
        throw new InvalidOperationException("Email:Provider is set to 'Acs' but Acs:ConnectionString is not configured.");

    builder.Services.AddTransient<IOutboundEmailSender, AcsOutboundEmailSender>();
}
else
{
    builder.Services.AddTransient<IOutboundEmailSender, ResendOutboundEmailSender>();
}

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
builder.Services.AddSingleton<IThumbnailJobQueue, ThumbnailJobQueue>();
builder.Services.AddHostedService<ThumbnailProcessorService>();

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

try
{
    using var scope = app.Services.CreateScope();
    var appDbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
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
    ResponseWriter = Microsoft.Extensions.Hosting.Extensions.WriteHealthResponse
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




