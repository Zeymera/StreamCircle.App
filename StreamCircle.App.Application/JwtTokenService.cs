using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using StreamCircle.App.Application.Abstractions;
using StreamCircle.App.Configuration;
using StreamCircle.App.Domain.Users;
using StreamCircle.App.SharedService.SecurityService;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;

namespace StreamCircle.App.Application;
public sealed class JwtTokenService(IOptions<JwtSetting> jwtOptions) : IJwtTokenService
{
    public string CreateToken(User user)
    {
        var jwtSetting = jwtOptions.Value;
        var secret = Encoding.UTF8.GetBytes(Protection.Unprotect(jwtSetting.Secret));
        if (secret.Length == 0 || secret is null)
        {
            throw new InvalidOperationException("JWT Key is not configured properly.");
        }
        var jwtToken = new JwtSecurityToken(
            issuer: jwtSetting.Issuer,
            audience: jwtSetting.Audience,
            claims: GetClaims(user),
            expires: DateTime.UtcNow.AddMinutes(jwtSetting.ExpiryMinutes),
            signingCredentials: CreateCredentials(secret));
        var jwt = new JwtSecurityTokenHandler().WriteToken(jwtToken);
        return jwt;
    }
    public byte[] GetRefreshToken()
    {
        var randomNumber = new byte[16];
        using var rng = RandomNumberGenerator.Create();
        rng.GetBytes(randomNumber);
        return randomNumber;
    }
    private static Claim[] GetClaims(User user) => [
            new Claim(ClaimTypes.Name, user.FirstName),
            new Claim(ClaimTypes.Surname, user.LastName),
            new Claim(ClaimTypes.NameIdentifier, user.Key.ToString()),
            new Claim("LangCode", user.LangCode ?? string.Empty),
        ];



    private static SigningCredentials CreateCredentials(byte[] securityKey)
        => new(new SymmetricSecurityKey(securityKey), SecurityAlgorithms.HmacSha512);
}