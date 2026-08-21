namespace StreamCircle.App.WebApi.Services.Emails;

internal static class EmailVerificationTemplate
{
    internal static (string Subject, string HtmlBody) Build(string firstName, string verificationLink, string code, string langCode)
    {
        var (subject, greeting, body, buttonText, codeLabel, expiry, fallback, footer) = langCode switch
        {
            "tr" => (
                Subject:    "Stream Circle e-posta adresinizi doğrulayın",
                Greeting:   $"Merhaba {firstName},",
                Body:       "Stream Circle hesabınızı etkinleştirmek için e-posta adresinizi doğrulamanız gerekiyor. Aşağıdaki butona tıklayın ya da kodu uygulamaya girin.",
                ButtonText: "E-postamı Doğrula",
                CodeLabel:  "Ya da bu kodu girin:",
                Expiry:     "Bu bağlantı ve kod <strong>24 saat</strong> içinde geçerliliğini yitirecektir.",
                Fallback:   "Yukarıdaki buton çalışmazsa bu bağlantıyı tarayıcınıza yapıştırın:",
                Footer:     "© 2026 Stream Circle. Tüm hakları saklıdır."
            ),
            "nl" => (
                Subject:    "Bevestig uw Stream Circle e-mailadres",
                Greeting:   $"Hoi {firstName},",
                Body:       "Bevestig uw e-mailadres om uw Stream Circle-account te activeren. Klik op de knop hieronder of voer de code in de app in.",
                ButtonText: "E-mail bevestigen",
                CodeLabel:  "Of voer deze code in:",
                Expiry:     "Deze link en code verlopen over <strong>24 uur</strong>.",
                Fallback:   "Als de knop hierboven niet werkt, kopieer en plak deze link in uw browser:",
                Footer:     "© 2026 Stream Circle. Alle rechten voorbehouden."
            ),
            _ => (
                Subject:    "Verify your Stream Circle email address",
                Greeting:   $"Hi {firstName},",
                Body:       "Please verify your email address to activate your Stream Circle account. Click the button below, or enter the code in the app.",
                ButtonText: "Verify My Email",
                CodeLabel:  "Or enter this code:",
                Expiry:     "This link and code expire in <strong>24 hours</strong>.",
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
                              <a href="{verificationLink}"
                                 style="display:inline-block;background:#004ac6;color:#ffffff;font-size:15px;font-weight:600;text-decoration:none;padding:14px 36px;border-radius:10px;">
                                {buttonText}
                              </a>
                            </td>
                          </tr>
                        </table>

                        <p style="margin:0 0 12px;font-size:13px;color:#434655;text-align:center;">{codeLabel}</p>
                        <table width="100%" cellpadding="0" cellspacing="0">
                          <tr>
                            <td align="center" style="padding:0 0 28px;">
                              <span style="display:inline-block;background:#f8f9fb;border:1px solid #e7e8ea;border-radius:10px;padding:14px 28px;font-size:28px;font-weight:700;letter-spacing:8px;color:#191c1e;">{code}</span>
                            </td>
                          </tr>
                        </table>

                        <p style="margin:0 0 8px;font-size:13px;color:#434655;line-height:1.6;">{expiry}</p>

                        <hr style="border:none;border-top:1px solid #e7e8ea;margin:28px 0;">

                        <p style="margin:0;font-size:12px;color:#8a8fa3;line-height:1.6;">
                          {fallback}<br>
                          <a href="{verificationLink}" style="color:#004ac6;word-break:break-all;">{verificationLink}</a>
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
