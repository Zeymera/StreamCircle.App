namespace StreamCircle.App.WebApi.Services.Emails;

internal static class EventDeletedRefundEmailTemplate
{
    internal static (string Subject, string HtmlBody) Build(string firstName, string eventName, string langCode)
    {
        var (subject, greeting, body, subtext, footer) = langCode switch
        {
            "tr" => (
                Subject:  $"\"{eventName}\" silindi – iadeniz işleme alındı",
                Greeting: $"Merhaba {firstName},",
                Body:     $"<strong>\"{eventName}\"</strong> etkinliğinizi sildiniz. Bu konuda yardımcı olamadığımız için üzgünüz.",
                Subtext:  "Bu etkinlik için yapılan Event Pass ödemesinin iadesi başlatıldı. Tutar, bankanıza bağlı olarak birkaç iş günü içinde hesabınıza yansıyacaktır.",
                Footer:   "© 2026 Stream Circle. Tüm hakları saklıdır."
            ),
            "nl" => (
                Subject:  $"\"{eventName}\" is verwijderd – uw terugbetaling is in behandeling",
                Greeting: $"Hoi {firstName},",
                Body:     $"U heeft uw evenement <strong>\"{eventName}\"</strong> verwijderd. Het spijt ons dat het zo is gelopen.",
                Subtext:  "De terugbetaling voor de Event Pass van dit evenement is gestart. Het bedrag wordt binnen enkele werkdagen op uw rekening teruggestort, afhankelijk van uw bank.",
                Footer:   "© 2026 Stream Circle. Alle rechten voorbehouden."
            ),
            _ => (
                Subject:  $"\"{eventName}\" was deleted – your refund is on its way",
                Greeting: $"Hi {firstName},",
                Body:     $"You deleted your event <strong>\"{eventName}\"</strong>. We're sorry to see it go.",
                Subtext:  "A refund for this event's Event Pass purchase has been initiated. Depending on your bank, it may take a few business days to appear on your statement.",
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
                      <td style="background:#434655;padding:32px 40px;text-align:center;">
                        <span style="color:#ffffff;font-size:22px;font-weight:700;letter-spacing:-0.3px;">Stream Circle</span>
                      </td>
                    </tr>

                    <tr>
                      <td style="padding:40px 40px 32px;">
                        <p style="margin:0 0 8px;font-size:24px;font-weight:700;color:#191c1e;">{greeting}</p>
                        <p style="margin:0 0 16px;font-size:15px;color:#434655;line-height:1.6;">{body}</p>
                        <p style="margin:0 0 28px;font-size:13px;color:#8a8fa3;line-height:1.6;">{subtext}</p>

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
