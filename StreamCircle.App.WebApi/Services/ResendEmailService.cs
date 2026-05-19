using Resend;
using StreamCircle.App.WebApi.Services.Abstractions;

namespace StreamCircle.App.WebApi.Services;

internal sealed class ResendEmailService(IResend resend, ILogger<ResendEmailService> logger) : IEmailService
{
    private const string From = "Stream Circle <noreply@streamcircle.app>";

    public async Task SendPasswordResetAsync(string toEmail, string firstName, string resetLink, CancellationToken ct = default)
    {
        var message = new EmailMessage
        {
            From    = From,
            Subject = "Reset your Stream Circle password",
            HtmlBody = BuildHtml(firstName, resetLink),
        };
        message.To.Add(toEmail);

        await resend.EmailSendAsync(message, ct);
        logger.LogInformation("Password reset email sent to {Email}.", MaskEmail(toEmail));
    }

    private static string BuildHtml(string firstName, string resetLink) => $"""
        <!DOCTYPE html>
        <html lang="en">
        <head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"></head>
        <body style="margin:0;padding:0;background:#f3f4f6;font-family:'Inter',Arial,sans-serif;">
          <table width="100%" cellpadding="0" cellspacing="0" style="background:#f3f4f6;padding:40px 16px;">
            <tr><td align="center">
              <table width="100%" style="max-width:480px;background:#ffffff;border-radius:16px;overflow:hidden;box-shadow:0 4px 24px rgba(0,0,0,0.07);">

                <!-- Header -->
                <tr>
                  <td style="background:#004ac6;padding:32px 40px;text-align:center;">
                    <span style="color:#ffffff;font-size:22px;font-weight:700;letter-spacing:-0.3px;">Stream Circle</span>
                  </td>
                </tr>

                <!-- Body -->
                <tr>
                  <td style="padding:40px 40px 32px;">
                    <p style="margin:0 0 8px;font-size:24px;font-weight:700;color:#191c1e;">Hi {firstName},</p>
                    <p style="margin:0 0 28px;font-size:15px;color:#434655;line-height:1.6;">
                      We received a request to reset the password for your Stream Circle account.
                      Click the button below to choose a new password.
                    </p>

                    <table width="100%" cellpadding="0" cellspacing="0">
                      <tr>
                        <td align="center" style="padding:8px 0 32px;">
                          <a href="{resetLink}"
                             style="display:inline-block;background:#004ac6;color:#ffffff;font-size:15px;font-weight:600;text-decoration:none;padding:14px 36px;border-radius:10px;">
                            Reset Password
                          </a>
                        </td>
                      </tr>
                    </table>

                    <p style="margin:0 0 8px;font-size:13px;color:#434655;line-height:1.6;">
                      This link expires in <strong>1 hour</strong>.
                      If you didn't request a password reset, you can safely ignore this email.
                    </p>

                    <hr style="border:none;border-top:1px solid #e7e8ea;margin:28px 0;">

                    <p style="margin:0;font-size:12px;color:#8a8fa3;line-height:1.6;">
                      If the button above doesn't work, copy and paste this link into your browser:<br>
                      <a href="{resetLink}" style="color:#004ac6;word-break:break-all;">{resetLink}</a>
                    </p>
                  </td>
                </tr>

                <!-- Footer -->
                <tr>
                  <td style="padding:20px 40px;background:#f8f9fb;border-top:1px solid #e7e8ea;text-align:center;">
                    <p style="margin:0;font-size:12px;color:#8a8fa3;">© 2026 Stream Circle. All rights reserved.</p>
                  </td>
                </tr>

              </table>
            </td></tr>
          </table>
        </body>
        </html>
        """;

    private static string MaskEmail(string email)
    {
        var at = email.IndexOf('@', StringComparison.Ordinal);
        return at <= 1 ? "***" : $"{email[0]}***{email[at..]}";
    }
}
