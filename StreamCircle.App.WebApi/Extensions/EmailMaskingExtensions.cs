namespace StreamCircle.App.WebApi.Extensions;

internal static class EmailMaskingExtensions
{
    // Mask email to avoid storing PII in logs: j***@example.com
    public static string MaskEmail(this string email)
    {
        var at = email.IndexOf('@', StringComparison.Ordinal);
        return at <= 1 ? "***" : $"{email[0]}***{email[at..]}";
    }
}
