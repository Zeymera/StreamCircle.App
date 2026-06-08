namespace StreamCircle.App.WebApi.Services.Emails;

internal static class AccountDeletedEmailTemplate
{
    internal static (string Subject, string HtmlBody) Build(string firstName, string langCode)
    {
        var (subject, greeting, body, note, footer) = langCode switch
        {
            "tr" => (
                Subject:  "Stream Circle hesabınız silindi",
                Greeting: $"Merhaba {firstName},",
                Body:     "Stream Circle hesabınız kalıcı olarak silindi. Tüm etkinlikleriniz, fotoğraflarınız ve videolarınız dahil tüm verileriniz sistemimizden kaldırıldı.",
                Note:     "Bu işlem geri alınamaz. Stream Circle'ı kullandığınız için teşekkür ederiz.",
                Footer:   "© 2026 Stream Circle. Tüm hakları saklıdır."
            ),
            "nl" => (
                Subject:  "Uw Stream Circle-account is verwijderd",
                Greeting: $"Hoi {firstName},",
                Body:     "Uw Stream Circle-account is permanent verwijderd. Al uw gegevens — inclusief evenementen, foto's en video's — zijn uit ons systeem verwijderd.",
                Note:     "Deze actie kan niet ongedaan worden gemaakt. Bedankt voor het gebruik van Stream Circle.",
                Footer:   "© 2026 Stream Circle. Alle rechten voorbehouden."
            ),
            _ => (
                Subject:  "Your Stream Circle account has been deleted",
                Greeting: $"Hi {firstName},",
                Body:     "Your Stream Circle account has been permanently deleted. All your data — including events, photos, and videos — has been removed from our systems.",
                Note:     "This action cannot be undone. Thank you for using Stream Circle.",
                Footer:   "© 2026 Stream Circle. All rights reserved."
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
                      <td style="background:linear-gradient(135deg, #004ac6 0%, #0066ff 100%);padding:32px 40px;text-align:center;">
                        <span style="color:#ffffff;font-size:22px;font-weight:700;letter-spacing:-0.3px;">Stream Circle</span>
                      </td>
                    </tr>

                    <tr>
                      <td style="padding:40px 40px 32px;">
                        <p style="margin:0 0 8px;font-size:24px;font-weight:700;color:#191c1e;">{greeting}</p>
                        <p style="margin:0 0 16px;font-size:15px;color:#434655;line-height:1.6;">{body}</p>
                        <p style="margin:0 0 28px;font-size:13px;color:#8a8fa3;line-height:1.6;">{note}</p>

                        <hr style="border:none;border-top:1px solid #e7e8ea;margin:28px 0;">

                        <p style="margin:0;font-size:12px;color:#8a8fa3;line-height:1.6;">
                          {(langCode == "tr" ? "Sorularınız mı var?" : langCode == "nl" ? "Vragen?" : "Questions?")}
                          <a href="mailto:support@streamcircle.app" style="color:#004ac6;">support@streamcircle.app</a>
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
