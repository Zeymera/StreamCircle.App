namespace StreamCircle.App.Domain.AppSettings;

public sealed class StripeOptions
{
    public string  SecretKey          { get; set; } = string.Empty;
    public string  WebhookSecret      { get; set; } = string.Empty;
    public string  StarterPriceId     { get; set; } = string.Empty;
    public string  ProPriceId         { get; set; } = string.Empty;
    public string  UnlimitedPriceId   { get; set; } = string.Empty;
    public Uri?  WebBaseUrl         { get; set; }
}
