using StreamCircle.App.WebApi.Services.Abstractions;
using System.Security.Cryptography;
using System.Text;

namespace StreamCircle.App.WebApi.Services;
internal sealed class UrlShorterService(ICurrentUserService currentUserService) : IUrlShorterService
{
    private const string DefaultUrl = "https://streamcircle.app";
    public async Task<Uri> ShortenUrlAsync(Guid Id)
    {
        var currentUser = await currentUserService.ResolveAsync();
        var shortCode = GenerateShortCode(currentUser.Id.Value, Id);
        return new Uri($"{DefaultUrl}/{shortCode}");
    }
    private static string GenerateShortCode(int userId, Guid Id)
    {
        var input = $"{userId:N}{Id:N}";
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Base62Encode(hash[..6]);
    }

    private static string Base62Encode(byte[] bytes)
    {
        const string chars = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz";
        var value = 0UL;
        foreach (var b in bytes)
        {
            //value = (value << 8) | b;
            value = value * 256 + b;
        }
        // base 62 only supports numerics and chars, so base 64 support spcial chars so it is not suitablefor this case.
        var result = new StringBuilder();
        do
        {
            result.Insert(0, chars[(int)(value % 62)]);
            value /= 62;
        } while (value > 0);
        return result.ToString();
    }
}
