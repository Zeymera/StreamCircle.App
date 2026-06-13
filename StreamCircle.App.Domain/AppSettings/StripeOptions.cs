namespace StreamCircle.App.Domain.AppSettings;

public sealed class StripeOptions
{
    public string  SecretKey          { get; set; } = string.Empty;
    public string  WebhookSecret      { get; set; } = string.Empty;
    public string  EventPassPriceIdUsd { get; set; } = string.Empty;
    public string  EventPassPriceIdEur { get; set; } = string.Empty;
    public string  EventPassPriceIdTry { get; set; } = string.Empty;
    public Uri?  WebBaseUrl         { get; set; }
}
