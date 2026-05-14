namespace StreamCircle.App.WebApi.Services;

internal static class StringService
{
    public static bool IsBase64String(string base64)
    {
        Span<byte> buffer = new(new byte[base64.Length]);
        return Convert.TryFromBase64String(base64, buffer, out _);
    }

    public static string Encrypt(string value) => throw new NotImplementedException();
}