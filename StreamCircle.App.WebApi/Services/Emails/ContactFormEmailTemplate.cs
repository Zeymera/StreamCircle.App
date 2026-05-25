using System.Net;

namespace StreamCircle.App.WebApi.Services.Emails;

internal static class ContactFormEmailTemplate
{
    internal static (string Subject, string HtmlBody) Build(
        string firstName, string lastName, string fromEmail, string topic, string message)
    {
        // HtmlEncode so users can't inject markup into the support inbox.
        var safeName    = WebUtility.HtmlEncode($"{firstName} {lastName}".Trim());
        var safeEmail   = WebUtility.HtmlEncode(fromEmail);
        var safeTopic   = WebUtility.HtmlEncode(topic);
        var safeMessage = WebUtility.HtmlEncode(message).Replace("\n", "<br>", StringComparison.Ordinal);

        var subject = $"[Contact] {topic}";

        var html = $"""
            <!DOCTYPE html>
            <html lang="en">
            <head><meta charset="utf-8"></head>
            <body style="margin:0;padding:0;background:#f3f4f6;font-family:'Inter',Arial,sans-serif;">
              <table width="100%" cellpadding="0" cellspacing="0" style="background:#f3f4f6;padding:32px 16px;">
                <tr><td align="center">
                  <table width="100%" style="max-width:560px;background:#ffffff;border-radius:12px;overflow:hidden;box-shadow:0 4px 16px rgba(0,0,0,0.05);">
                    <tr><td style="background:#004ac6;padding:24px 32px;">
                      <p style="margin:0;color:#ffffff;font-size:18px;font-weight:700;">New contact form submission</p>
                    </td></tr>
                    <tr><td style="padding:28px 32px;">
                      <table width="100%" cellpadding="0" cellspacing="0" style="border-collapse:collapse;">
                        <tr><td style="padding:8px 0;font-size:13px;color:#8a8fa3;width:90px;">From</td>
                            <td style="padding:8px 0;font-size:14px;color:#191c1e;">{safeName}</td></tr>
                        <tr><td style="padding:8px 0;font-size:13px;color:#8a8fa3;">Email</td>
                            <td style="padding:8px 0;font-size:14px;color:#191c1e;"><a href="mailto:{safeEmail}" style="color:#004ac6;text-decoration:none;">{safeEmail}</a></td></tr>
                        <tr><td style="padding:8px 0;font-size:13px;color:#8a8fa3;">Topic</td>
                            <td style="padding:8px 0;font-size:14px;color:#191c1e;">{safeTopic}</td></tr>
                      </table>
                      <hr style="border:none;border-top:1px solid #e7e8ea;margin:20px 0;">
                      <p style="margin:0 0 8px;font-size:13px;color:#8a8fa3;">Message</p>
                      <p style="margin:0;font-size:14px;color:#191c1e;line-height:1.6;">{safeMessage}</p>
                    </td></tr>
                    <tr><td style="padding:16px 32px;background:#f8f9fb;border-top:1px solid #e7e8ea;">
                      <p style="margin:0;font-size:12px;color:#8a8fa3;">Reply directly to this email to reach {safeEmail}.</p>
                    </td></tr>
                  </table>
                </td></tr>
              </table>
            </body>
            </html>
            """;

        return (subject, html);
    }
}
