using StreamCircle.App.Application.Abstractions;
using System.Security.Cryptography;
using System.Text;

namespace StreamCircle.App.Application;
public class UrlShorterService(ICurrentUserService currentUserService) : IUrlShorterService
{
    private const string DefaultUrl = "https://streamcircle.app";
    public Uri ShortenUrl(Guid gatheringId)
    {
        var userId = currentUserService.UserId;
        var shortCode = GenerateShortCode(userId, gatheringId);
        return new Uri($"{DefaultUrl}/s/{shortCode}");
    }
    private static string GenerateShortCode(Guid userId, Guid gatheringId)
    {
        var input = $"{userId:N}{gatheringId:N}";
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Base62Encode(hash[..6]);
    }

    private static string Base62Encode(byte[] bytes)
    {
        const string chars = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz";
        var value = 0UL;
        foreach (var b in bytes)
        {
            value = (value << 8) | b;
        }
        var result = new StringBuilder();
        do
        {
            result.Insert(0, chars[(int)(value % 62)]);
            value /= 62;
        } while (value > 0);
        return result.ToString();
    }
}
