namespace StreamCircle.App.Domain.AppSettings;

public sealed class StripeOptions
{
    public string  SecretKey          { get; set; } = string.Empty;
    public string  WebhookSecret      { get; set; } = string.Empty;
    public string  StarterPriceId     { get; set; } = string.Empty;
    public string  ProPriceId         { get; set; } = string.Empty;
    public string  UnlimitedPriceId   { get; set; } = string.Empty;
    /// <summary>Base URL for success/cancel redirects (web frontend). E.g. https://app.streamcircle.io</summary>
    public string  WebBaseUrl         { get; set; } = string.Empty;
}
