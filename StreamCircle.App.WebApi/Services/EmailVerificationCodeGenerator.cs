using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace StreamCircle.App.WebApi.Services;

internal static class EmailVerificationCodeGenerator
{
    // 6-digit numeric code (000000-999999), generated with a CSPRNG so it can't be predicted.
    public static string GenerateCode() =>
        RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6", CultureInfo.InvariantCulture);

    public static string HashCode(string code) =>
        Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(code)));
}
