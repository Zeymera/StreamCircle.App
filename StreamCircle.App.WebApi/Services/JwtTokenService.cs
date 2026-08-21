using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using StreamCircle.App.Domain.AppSettings;
using StreamCircle.App.Domain.Users;
using StreamCircle.App.WebApi.Extensions;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;

namespace StreamCircle.App.WebApi.Services;
internal sealed class JwtTokenService(IOptions<JwtSecurityTokenOption> options, TimeProvider time)
{
    private const int _expiryMinutes = 15;
    public (string Token, DateTime ExpiresAt) GenerateToken(Guid sessionId, User user)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(options.Value.SigningKey));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var now       = time.GetUtcNow().UtcDateTime;
        var expiresAt = now.AddMinutes(_expiryMinutes);
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub,        sessionId.ToString("D")),
            new(JwtRegisteredClaimNames.UniqueName, user.EmailAddress),
            new(JwtRegisteredClaimNames.Jti,        Guid.NewGuid().ToString("D")),
        };

        var token = new JwtSecurityToken(
            issuer: options.Value.Issuer,
            audience: options.Value.Audience,
            claims: claims,
            notBefore: now,
            expires: expiresAt,
            signingCredentials: credentials);

        return (new JwtSecurityTokenHandler().WriteToken(token), expiresAt);
    }

    public static string GenerateRefreshToken()
    {
        var bytes = new byte[64];
        RandomNumberGenerator.Fill(bytes);
        return Convert.ToBase64String(bytes);
    }

    public static string HashRefreshToken(string token) =>
        Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    public string GeneratePasswordResetToken(string email)
    {
        var key         = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(options.Value.SigningKey));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, email),
            new Claim("purpose", "password-reset"),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("D")),
        };
        // Always use UTC time for token expiration. Client timezone differences are handled by ClockSkew tolerance.
        var resetNow = time.GetUtcNow().UtcDateTime;
        var token = new JwtSecurityToken(
            issuer:            options.Value.Issuer,
            audience:          options.Value.Audience,
            claims:            claims,
            notBefore:         resetNow,
            expires:           resetNow.AddHours(2),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public string GenerateEmailVerificationToken(string email)
    {
        var key         = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(options.Value.SigningKey));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, email),
            new Claim("purpose", "email-verify"),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("D")),
        };
        // Always use UTC time for token expiration. Client timezone differences are handled by ClockSkew tolerance.
        var verifyNow = time.GetUtcNow().UtcDateTime;
        var token = new JwtSecurityToken(
            issuer:            options.Value.Issuer,
            audience:          options.Value.Audience,
            claims:            claims,
            notBefore:         verifyNow,
            expires:           verifyNow.AddHours(24),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public string? ValidateEmailVerificationToken(string token, ILogger? logger = null)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(options.Value.SigningKey));
        try
        {
            var handler = new JwtSecurityTokenHandler { MapInboundClaims = false };
            var principal = handler.ValidateToken(token,
                new TokenValidationParameters
                {
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey         = key,
                    ValidateIssuer           = true,
                    ValidIssuer              = options.Value.Issuer,
                    ValidateAudience         = true,
                    ValidAudience            = options.Value.Audience,
                    ValidateLifetime         = true,
                    ClockSkew                = TimeSpan.FromMinutes(10),
                }, out _);

            var purpose = principal.FindFirstValue("purpose");
            if (purpose != "email-verify")
            {
                logger?.LogWarning("Email verification token purpose mismatch. Expected='email-verify', Got='{Purpose}'", purpose ?? "null");
                return null;
            }

            return principal.FindFirstValue(JwtRegisteredClaimNames.Sub);
        }
        catch (Exception ex)
        {
            logger?.LogWarning("Email verification token validation failed ({ExceptionType}): {Reason}",
                ex.GetType().Name, ex.Message);
            return null;
        }
    }

    public string? ValidatePasswordResetToken(string token, ILogger? logger = null)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(options.Value.SigningKey));
        try
        {
            // 10-minute ClockSkew tolerance handles server/client timezone differences and minor clock drift.
            // Tokens are generated in UTC but clients may be in different timezones.
            logger?.LogDebug("Validating password reset token. Issuer={Issuer}, Audience={Audience}, ClockSkew=10min",
                options.Value.Issuer, options.Value.Audience);

            // MapInboundClaims=false keeps the original JWT claim names (e.g. "sub")
            // instead of remapping them to ClaimTypes.* — matches JWT Bearer auth config
            // in ConfigureJwtBearerOptions and lets FindFirstValue(Sub) below succeed.
            var handler = new JwtSecurityTokenHandler { MapInboundClaims = false };
            var principal = handler.ValidateToken(token,
                new TokenValidationParameters
                {
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey         = key,
                    ValidateIssuer           = true,
                    ValidIssuer              = options.Value.Issuer,
                    ValidateAudience         = true,
                    ValidAudience            = options.Value.Audience,
                    ValidateLifetime         = true,
                    ClockSkew                = TimeSpan.FromMinutes(10),
                }, out SecurityToken validatedToken);

            logger?.LogDebug("Token signature and claims validated successfully. Token expiry: {Expiry}",
                validatedToken?.ValidTo);

            var purpose = principal.FindFirstValue("purpose");
            if (purpose != "password-reset")
            {
                logger?.LogWarning("Token purpose mismatch. Expected='password-reset', Got='{Purpose}'", purpose ?? "null");
                return null;
            }

            var email = principal.FindFirstValue(JwtRegisteredClaimNames.Sub);
            logger?.LogInformation("Password reset token validated successfully for email: {Email}", email?.MaskEmail());
            return email;
        }
        catch (SecurityTokenExpiredException ex)
        {
            logger?.LogWarning("Password reset token has expired: {ExpiryTime}", ex.Expires);
            return null;
        }
        catch (SecurityTokenInvalidSignatureException ex)
        {
            logger?.LogWarning("Password reset token has invalid signature. Signing key may have changed. Error: {Error}", ex.Message);
            return null;
        }
        catch (SecurityTokenInvalidIssuerException ex)
        {
            logger?.LogWarning("Password reset token has invalid issuer. Expected={Expected}, Error={Error}",
                options.Value.Issuer, ex.Message);
            return null;
        }
        catch (SecurityTokenInvalidAudienceException ex)
        {
            logger?.LogWarning("Password reset token has invalid audience. Expected={Expected}, Error={Error}",
                options.Value.Audience, ex.Message);
            return null;
        }
        catch (Exception ex)
        {
            logger?.LogWarning("Password reset token validation failed ({ExceptionType}): {Reason}",
                ex.GetType().Name, ex.Message);
            return null;
        }
    }
}
