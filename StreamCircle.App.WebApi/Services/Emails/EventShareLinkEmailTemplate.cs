namespace StreamCircle.App.WebApi.Services.Emails;

internal static class EventShareLinkEmailTemplate
{
    internal static (string Subject, string HtmlBody) Build(
        string eventName, string eventHeader, string uploadUrl, string langCode)
    {
        var (subject, headline, intro, buttonText, expiry, fallback, footer) = langCode switch
        {
            "tr" => (
                Subject:    $"Fotoğraflarınızı paylaşın – {eventName}",
                Headline:   $"Hoş geldiniz!",
                Intro:      $"<strong>{eventHeader}</strong> etkinliğine katıldığınız için teşekkürler! Aşağıdaki butona tıklayarak fotoğraf ve videolarınızı yükleyin — hesap gerekmez.",
                ButtonText: "Fotoğrafları Yükle",
                Expiry:     "Bu bağlantı etkinlik süresince geçerlidir.",
                Fallback:   "Buton çalışmazsa bu bağlantıyı tarayıcınıza yapıştırın:",
                Footer:     "© 2026 Stream Circle. Tüm hakları saklıdır."
            ),
            "nl" => (
                Subject:    $"Deel uw foto's – {eventName}",
                Headline:   "Welkom!",
                Intro:      $"Bedankt voor uw aanwezigheid bij <strong>{eventHeader}</strong>! Klik op de knop hieronder om uw foto's en video's te uploaden — geen account nodig.",
                ButtonText: "Foto's uploaden",
                Expiry:     "Deze link is geldig zolang het evenement actief is.",
                Fallback:   "Als de knop niet werkt, kopieer dan deze link naar uw browser:",
                Footer:     "© 2026 Stream Circle. Alle rechten voorbehouden."
            ),
            _ => (
                Subject:    $"Share your photos – {eventName}",
                Headline:   "Welcome!",
                Intro:      $"Thank you for attending <strong>{eventHeader}</strong>! Click the button below to upload your photos and videos — no account needed.",
                ButtonText: "Upload Photos",
                Expiry:     "This link is valid while the event is active.",
                Fallback:   "If the button doesn't work, copy and paste this link into your browser:",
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
                        <p style="margin:0 0 8px;font-size:24px;font-weight:700;color:#191c1e;">{headline}</p>
                        <p style="margin:0 0 28px;font-size:15px;color:#434655;line-height:1.6;">{intro}</p>

                        <table width="100%" cellpadding="0" cellspacing="0">
                          <tr>
                            <td align="center" style="padding:8px 0 32px;">
                              <a href="{uploadUrl}"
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
                          <a href="{uploadUrl}" style="color:#004ac6;word-break:break-all;">{uploadUrl}</a>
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
