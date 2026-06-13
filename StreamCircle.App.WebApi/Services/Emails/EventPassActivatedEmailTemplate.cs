namespace StreamCircle.App.WebApi.Services.Emails;

internal static class EventPassActivatedEmailTemplate
{
    internal static (string Subject, string HtmlBody) Build(string firstName, string eventName, string dashboardUrl, string langCode)
    {
        var (subject, greeting, body, subtext, cta, footer) = langCode switch
        {
            "tr" => (
                Subject:  $"🎉 Event Pass'iniz aktif – {eventName}",
                Greeting: $"Merhaba {firstName},",
                Body:     $"Ödemeniz alındı ve <strong>\"{eventName}\"</strong> etkinliğiniz için Event Pass'iniz aktif edildi!",
                Subtext:  "QR kodunuz ve paylaşım bağlantınız artık canlı — konuklarınız hesap oluşturmadan fotoğraf ve video yükleyebilir (toplam 500 dosyaya kadar).",
                Cta:      "Etkinliğimi Görüntüle",
                Footer:   "© 2026 Stream Circle. Tüm hakları saklıdır."
            ),
            "nl" => (
                Subject:  $"🎉 Uw Event Pass is actief – {eventName}",
                Greeting: $"Hoi {firstName},",
                Body:     $"Uw betaling is ontvangen en de Event Pass voor <strong>\"{eventName}\"</strong> is geactiveerd!",
                Subtext:  "Uw QR-code en deellink zijn nu live — gasten kunnen foto's en video's uploaden zonder account (tot 500 bestanden in totaal).",
                Cta:      "Mijn evenement bekijken",
                Footer:   "© 2026 Stream Circle. Alle rechten voorbehouden."
            ),
            _ => (
                Subject:  $"🎉 Your Event Pass is active – {eventName}",
                Greeting: $"Hi {firstName},",
                Body:     $"Your payment went through and the Event Pass for <strong>\"{eventName}\"</strong> is now active!",
                Subtext:  "Your QR code and sharing link are live — guests can upload photos and videos without an account (up to 500 files total).",
                Cta:      "View My Event",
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
                      <td style="background:linear-gradient(135deg, #15803d 0%, #22c55e 100%);padding:32px 40px;text-align:center;">
                        <span style="color:#ffffff;font-size:22px;font-weight:700;letter-spacing:-0.3px;">Stream Circle</span>
                      </td>
                    </tr>

                    <tr>
                      <td style="padding:40px 40px 32px;">
                        <p style="margin:0 0 8px;font-size:24px;font-weight:700;color:#191c1e;">{greeting}</p>
                        <p style="margin:0 0 8px;font-size:15px;color:#434655;line-height:1.6;">{body}</p>
                        <p style="margin:0 0 28px;font-size:13px;color:#8a8fa3;line-height:1.6;">{subtext}</p>

                        <table width="100%" cellpadding="0" cellspacing="0">
                          <tr>
                            <td align="center" style="padding:8px 0 32px;">
                              <a href="{dashboardUrl}"
                                 style="display:inline-block;background:#004ac6;color:#ffffff;font-size:15px;font-weight:600;text-decoration:none;padding:14px 36px;border-radius:10px;">
                                {cta}
                              </a>
                            </td>
                          </tr>
                        </table>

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
