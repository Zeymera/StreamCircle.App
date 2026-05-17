namespace StreamCircle.App.WebApi.Services;

internal sealed class R2Options
{
    public string AccessKeyId { get; set; } = string.Empty;
    public string SecretKey   { get; set; } = string.Empty;
    public string AccountId   { get; set; } = string.Empty;
    public string BucketName  { get; set; } = string.Empty;
    public string Endpoint => $"https://{AccountId}.r2.cloudflarestorage.com";

    /// <summary>
    /// Optional Cloudflare CDN / custom domain URL (e.g. "https://cdn.streamcircle.app").
    /// When set, file downloads are served as redirects to this URL instead of being proxied
    /// through the server. Stats (DownloadCount) are still incremented before the redirect.
    /// Leave empty until the R2 bucket's custom domain is configured.
    /// </summary>
    public string? CdnPublicUrl { get; set; }
}
