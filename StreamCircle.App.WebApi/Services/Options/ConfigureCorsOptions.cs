using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.Extensions.Options;
using StreamCircle.App.Domain.AppSettings;

namespace StreamCircle.App.WebApi.Services;

internal sealed class ConfigureCorsOptions(
    IOptions<AllowedOriginOption> allowedOrigins,
    IWebHostEnvironment environment)
    : IConfigureNamedOptions<CorsOptions>
{
    internal const string DevPolicy = "DevCorsPolicy";
    internal const string PrdPolicy = "PrdCorsPolicy";

    public void Configure(string? name, CorsOptions options) => Configure(options);

    public void Configure(CorsOptions options)
    {
        options.AddPolicy(DevPolicy, policy =>
            policy.AllowAnyOrigin()
                  .AllowAnyHeader()
                  .AllowAnyMethod());

        if (!environment.IsDevelopment())
            options.AddPolicy(PrdPolicy, policy =>
                policy.WithOrigins([.. allowedOrigins.Value.AllowedOrigins])
                      .AllowAnyHeader()
                      .AllowAnyMethod()
                      .AllowCredentials());
    }
}
