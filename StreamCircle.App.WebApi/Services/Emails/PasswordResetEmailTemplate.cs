namespace StreamCircle.App.WebApi.Services.Emails;

internal static class PasswordResetEmailTemplate
{
    internal static (string Subject, string HtmlBody) Build(string firstName, string resetLink, string langCode)
    {
        var (subject, greeting, body, buttonText, expiry, fallback, footer) = langCode switch
        {
            "tr" => (
                Subject:    "Stream Circle şifrenizi sıfırlayın",
                Greeting:   $"Merhaba {firstName},",
                Body:       "Stream Circle hesabınız için şifre sıfırlama talebi aldık. Yeni şifrenizi belirlemek için aşağıdaki butona tıklayın.",
                ButtonText: "Şifreyi Sıfırla",
                Expiry:     "Bu bağlantı <strong>1 saat</strong> içinde geçerliliğini yitirecektir. Şifre sıfırlama talebinde bulunmadıysanız bu e-postayı görmezden gelebilirsiniz.",
                Fallback:   "Yukarıdaki buton çalışmazsa bu bağlantıyı tarayıcınıza yapıştırın:",
                Footer:     "© 2026 Stream Circle. Tüm hakları saklıdır."
            ),
            "nl" => (
                Subject:    "Stel uw Stream Circle wachtwoord opnieuw in",
                Greeting:   $"Hoi {firstName},",
                Body:       "We hebben een verzoek ontvangen om het wachtwoord van uw Stream Circle-account opnieuw in te stellen. Klik op de knop hieronder om een nieuw wachtwoord te kiezen.",
                ButtonText: "Wachtwoord opnieuw instellen",
                Expiry:     "Deze link verloopt over <strong>1 uur</strong>. Als u geen wachtwoordreset hebt aangevraagd, kunt u deze e-mail veilig negeren.",
                Fallback:   "Als de knop hierboven niet werkt, kopieer en plak deze link in uw browser:",
                Footer:     "© 2026 Stream Circle. Alle rechten voorbehouden."
            ),
            _ => (
                Subject:    "Reset your Stream Circle password",
                Greeting:   $"Hi {firstName},",
                Body:       "We received a request to reset the password for your Stream Circle account. Click the button below to choose a new password.",
                ButtonText: "Reset Password",
                Expiry:     "This link expires in <strong>1 hour</strong>. If you didn't request a password reset, you can safely ignore this email.",
                Fallback:   "If the button above doesn't work, copy and paste this link into your browser:",
                Footer:     "© 2026 Stream Circle. All rights reserved."
            )
        };

        var html = $"""
            <!DOCTYPE html>
            <html lang="{langCode}">
            <head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"></head>
            <body style="margin:0;padding:0;background:#f3f4f6;font-family:'Inter',Arial,sans-serif;">
              <table width="100%" cellpadding="0" cellspacing="0" style="background:#f3f4f6;padding:40px 16px;">
                <tr><td align="center">
                  <table width="100%" style="max-width:480px;background:#ffffff;border-radius:16px;overflow:hidden;box-shadow:0 4px 24px rgba(0,0,0,0.07);">

                    <tr>
                      <td style="background:#004ac6;padding:32px 40px;text-align:center;">
                        <span style="color:#ffffff;font-size:22px;font-weight:700;letter-spacing:-0.3px;">Stream Circle</span>
                      </td>
                    </tr>

                    <tr>
                      <td style="padding:40px 40px 32px;">
                        <p style="margin:0 0 8px;font-size:24px;font-weight:700;color:#191c1e;">{greeting}</p>
                        <p style="margin:0 0 28px;font-size:15px;color:#434655;line-height:1.6;">{body}</p>

                        <table width="100%" cellpadding="0" cellspacing="0">
                          <tr>
                            <td align="center" style="padding:8px 0 32px;">
                              <a href="{resetLink}"
                                 style="display:inline-block;background:#004ac6;color:#ffffff;font-size:15px;font-weight:600;text-decoration:none;padding:14px 36px;border-radius:10px;">
                                {buttonText}
                              </a>
                            </td>
                          </tr>
                        </table>

                        <p style="margin:0 0 8px;font-size:13px;color:#434655;line-height:1.6;">{expiry}</p>

                        <hr style="border:none;border-top:1px solid #e7e8ea;margin:28px 0;">

                        <p style="margin:0;font-size:12px;color:#8a8fa3;line-height:1.6;">
                          {fallback}<br>
                          <a href="{resetLink}" style="color:#004ac6;word-break:break-all;">{resetLink}</a>
                        </p>
                      </td>
                    </tr>

                    <tr>
                      <td style="padding:20px 40px;background:#f8f9fb;border-top:1px solid #e7e8ea;text-align:center;">
                        <p style="margin:0;font-size:12px;color:#8a8fa3;">{footer}</p>
                      </td>
                    </tr>

                  </table>
                </td></tr>
              </table>
            </body>
            </html>
            """;

        return (subject, html);
    }
}
