using FluentValidation;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;
using StreamCircle.App.Domain.AppSettings;
using StreamCircle.App.Infrastructure;
using StreamCircle.App.WebApi.EndPoints.Auths;
using StreamCircle.App.WebApi.EndPoints.Dashboard;
using StreamCircle.App.WebApi.EndPoints.Events;
using StreamCircle.App.WebApi.EndPoints.QrCodeGenerators;
using StreamCircle.App.WebApi.EndPoints.Users;
using StreamCircle.App.WebApi.Extensions;
using StreamCircle.App.WebApi.Services;
using StreamCircle.App.WebApi.Services.Abstractions;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(o => o.AddServerHeader = false);

builder.AddServiceDefaults();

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


builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<IValidator<StreamCircle.App.Contracts.Auths.Requests.LoginRequest>,    StreamCircle.App.WebApi.Validators.LoginRequestValidator>();
builder.Services.AddScoped<IValidator<StreamCircle.App.Contracts.Users.Requests.RegisterRequest>, StreamCircle.App.WebApi.Validators.RegisterRequestValidator>();
builder.Services.AddScoped<IValidator<StreamCircle.App.Contracts.Auths.Requests.PasswordChangeRequest>, StreamCircle.App.WebApi.Validators.PasswordChangeRequestValidator>();
builder.Services.AddScoped<IValidator<StreamCircle.App.Contracts.Events.Requests.CreateEventRequest>, StreamCircle.App.WebApi.Validators.CreateEventRequestValidator>();
builder.Services.AddScoped<IValidator<StreamCircle.App.Contracts.Events.Requests.UpdateEventRequest>, StreamCircle.App.WebApi.Validators.UpdateEventRequestValidator>();
builder.Services.AddScoped<IValidator<StreamCircle.App.Contracts.Users.Requests.ForgotPasswordRequest>, StreamCircle.App.WebApi.Validators.ForgotPasswordRequestValidator>();
builder.Services.AddScoped<IValidator<StreamCircle.App.Contracts.Users.Requests.ResetPasswordRequest>, StreamCircle.App.WebApi.Validators.ResetPasswordRequestValidator>();
builder.Services.InstallInfrastructure();
builder.Services.AddScoped<ICurrentUserService, CurrentUserService>();
builder.Services.AddSingleton<JwtTokenService>();
builder.Services.AddScoped<IUserService, UserService>();
builder.Services.AddScoped<IUrlShorterService, UrlShorterService>();
builder.Services.AddScoped<IQrCodeGeneratorService, QrCodeGeneratorService>();

builder.Services.AddCors();
builder.Services.ConfigureOptions<ConfigureCorsOptions>();

builder.Services.AddAuthorization();
builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultScheme = JwtBearerDefaults.AuthenticationScheme;
}).AddJwtBearer();

builder.Services.ConfigureOptions<ConfigureJwtBearerOptions>();

var app = builder.Build();

#if DEBUG
try
{
    using var scope = app.Services.CreateScope();
    var appDbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await new DatabaseMigrationService(appDbContext).MigrateAsync();
}
catch (Exception ex)
{
    app.Logger.LogError(ex, "Migration failed — continuing startup without migrations.");
}
#endif
app.SetupExceptionHandler();
app.UseCors(app.Environment.IsDevelopment()
    ? ConfigureCorsOptions.DevPolicy
    : ConfigureCorsOptions.PrdPolicy);
app.UseAuthentication();
app.UseAuthorization();
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();    
}
app.MapDefaultEndpoints();
app.MapAuthenticationEndPoints();
app.MapDashboardEndPoints();
app.MapQrCodeGeneratorEndPoints();
app.MapUserEndPoints();
app.MapEventEndPoints();

app.UseHttpsRedirection();

await app.RunAsync();




