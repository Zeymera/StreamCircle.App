namespace StreamCircle.App.WebApi.Services.Abstractions;

/// <summary>
/// Low-level transport for actually delivering a queued <see cref="Domain.Emails.OutboxEmail"/>.
/// Swappable so the outbox processor doesn't care whether the wire provider is
/// Resend or Azure Communication Services (see Email:Provider configuration).
/// </summary>
internal interface IOutboundEmailSender
{
    Task<OutboundEmailSendResult> SendAsync(string from, string to, string subject, string htmlBody, CancellationToken ct = default);
}

internal readonly record struct OutboundEmailSendResult(bool Success, string? Error)
{
    public static OutboundEmailSendResult Succeeded() => new(true, null);

    public static OutboundEmailSendResult Failed(string error) => new(false, error);
}
