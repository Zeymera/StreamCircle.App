using System.Security.Cryptography;
using System.Text;

namespace StreamCircle.App.SharedService.SecurityService;
public static class Hasher
{
    public static HashResult CreateHashSHA512(string text)
    {
        using var hmac = new HMACSHA512();
        return new HashResult(Convert.ToBase64String(hmac.Key), Convert.ToBase64String(hmac.ComputeHash(Encoding.UTF8.GetBytes(text))));
    }
    public static bool IsBase64(string base64String)
    {
        ArgumentNullException.ThrowIfNull(base64String);
        Span<byte> buffer = new(new byte[base64String.Length]);
        return Convert.TryFromBase64String(base64String, buffer, out _);
    }
    public static bool VerifyHashSHA512(byte[] passText, byte[] storedHash, byte[] storedSalt)
    {
        ArgumentNullException.ThrowIfNull(passText);
        ArgumentNullException.ThrowIfNull(storedHash);
        ArgumentNullException.ThrowIfNull(storedSalt);

        using var hmac = new HMACSHA512(storedSalt);
        var computedHash = hmac.ComputeHash(passText);
        for (int i = 0; i < computedHash.Length; i++)
        {
            if (computedHash[i] != storedHash[i]) return false;
        }
        return true;
    }
}
