using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using StreamCircle.App.Domain.AppSettings;
using System.Text;

namespace StreamCircle.App.WebApi.Services;

internal sealed class ConfigureJwtBearerOptions(
    IOptions<JwtSecurityTokenOption> jwtSecurityTokenOptions,
    IWebHostEnvironment environment)
    : IConfigureNamedOptions<JwtBearerOptions>
{
    public void Configure(string? name, JwtBearerOptions options) => Configure(options);

    public void Configure(JwtBearerOptions options)
    {
        var jwt = jwtSecurityTokenOptions.Value;

        options.SaveToken              = true;
        options.RequireHttpsMetadata   = !environment.IsDevelopment();

        // Prevent JwtBearerHandler from remapping standard JWT claim names to legacy
        // WS-Federation URIs (e.g. "sub" → ClaimTypes.NameIdentifier).
        // With this false, FindFirstValue(JwtRegisteredClaimNames.Sub) works as expected.
        options.MapInboundClaims = false;

        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer           = true,
            ValidateAudience         = true,
            ValidateIssuerSigningKey = true,
            ValidateLifetime         = true,

            ValidIssuer              = jwt.Issuer,
            ValidAudience            = jwt.Audience,
            IssuerSigningKey         = new SymmetricSecurityKey(
                                           Encoding.UTF8.GetBytes(jwt.SigningKey)),
            ClockSkew                = TimeSpan.Zero
        };
    }

}