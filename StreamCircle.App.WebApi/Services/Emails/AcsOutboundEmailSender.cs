using Azure;
using Azure.Communication.Email;
using StreamCircle.App.WebApi.Services.Abstractions;

namespace StreamCircle.App.WebApi.Services.Emails;

/// <summary>
/// Azure Communication Services transport. Selected via Email:Provider = "Acs".
/// </summary>
internal sealed class AcsOutboundEmailSender(EmailClient emailClient) : IOutboundEmailSender
{
    public async Task<OutboundEmailSendResult> SendAsync(string from, string to, string subject, string htmlBody, CancellationToken ct = default)
    {
        var message = new EmailMessage(
            senderAddress: ExtractAddress(from),
            content: new EmailContent(subject) { Html = htmlBody },
            recipients: new EmailRecipients([new EmailAddress(to)]));

        EmailSendOperation operation;
        try
        {
            operation = await emailClient.SendAsync(WaitUntil.Completed, message, ct);
        }
        catch (RequestFailedException ex)
        {
            return OutboundEmailSendResult.Failed(ex.Message);
        }

        return operation.Value.Status == EmailSendStatus.Succeeded
            ? OutboundEmailSendResult.Succeeded()
            : OutboundEmailSendResult.Failed($"ACS send status: {operation.Value.Status}");
    }

    // OutboxEmail.From is stored as "Display Name <address>" (Resend's format). ACS only
    // accepts the bare address here — the display name is configured on the domain's
    // verified MailFrom address in the Azure portal/CLI instead.
    private static string ExtractAddress(string from)
    {
        var start = from.IndexOf('<', StringComparison.Ordinal);
        var end   = from.IndexOf('>', StringComparison.Ordinal);
        return start >= 0 && end > start
            ? from[(start + 1)..end]
            : from;
    }
}
