using Resend;
using StreamCircle.App.WebApi.Services.Abstractions;

namespace StreamCircle.App.WebApi.Services.Emails;

/// <summary>Resend transport. Kept alongside <see cref="AcsOutboundEmailSender"/> during the ACS migration.</summary>
internal sealed class ResendOutboundEmailSender(IResend resend) : IOutboundEmailSender
{
    public async Task<OutboundEmailSendResult> SendAsync(string from, string to, string subject, string htmlBody, CancellationToken ct = default)
    {
        var message = new EmailMessage
        {
            From     = from,
            Subject  = subject,
            HtmlBody = htmlBody,
        };
        message.To.Add(to);

        await resend.EmailSendAsync(message, ct);
        return OutboundEmailSendResult.Succeeded();
    }
}
