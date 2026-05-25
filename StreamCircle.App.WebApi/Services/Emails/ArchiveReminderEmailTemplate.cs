namespace StreamCircle.App.WebApi.Services.Emails;

internal static class ArchiveReminderEmailTemplate
{
    internal static (string Subject, string HtmlBody) Build(
        string firstName, string eventName, int fileCount, int daysUntilArchive,
        string dashboardUrl, string langCode)
    {
        var (subject, greeting, body, cta, footer) = langCode switch
        {
            "tr" => (
                Subject:  $"⏰ {eventName} {daysUntilArchive} gün içinde arşivlenecek",
                Greeting: $"Merhaba {firstName},",
                Body:     $"\"{eventName}\" etkinliğinizdeki <strong>{fileCount} dosya</strong> {daysUntilArchive} gün içinde arşivlenecek ve ardından kalıcı olarak silinecek. Bu süre içinde her şeyi indirmek için zamanınız var.",
                Cta:      "Dosyalarımı indir",
                Footer:   "© 2026 Stream Circle. Tüm hakları saklıdır."
            ),
            "nl" => (
                Subject:  $"⏰ {eventName} wordt over {daysUntilArchive} dagen gearchiveerd",
                Greeting: $"Hoi {firstName},",
                Body:     $"De <strong>{fileCount} bestanden</strong> in uw evenement \"{eventName}\" worden over {daysUntilArchive} dagen gearchiveerd en daarna permanent verwijderd. U heeft tot dan om alles te downloaden.",
                Cta:      "Mijn bestanden downloaden",
                Footer:   "© 2026 Stream Circle. Alle rechten voorbehouden."
            ),
            _ => (
                Subject:  $"⏰ {eventName} will be archived in {daysUntilArchive} days",
                Greeting: $"Hi {firstName},",
                Body:     $"The <strong>{fileCount} files</strong> in your event \"{eventName}\" will be archived in {daysUntilArchive} days and then permanently deleted. You have until then to download everything.",
                Cta:      "Download my files",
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
                    <tr><td style="background:linear-gradient(135deg, #d97706 0%, #f59e0b 100%);padding:32px 40px;text-align:center;">
                      <span style="color:#ffffff;font-size:22px;font-weight:700;letter-spacing:-0.3px;">Stream Circle</span>
                    </td></tr>
                    <tr><td style="padding:40px 40px 32px;">
                      <p style="margin:0 0 12px;font-size:22px;font-weight:700;color:#191c1e;">{greeting}</p>
                      <p style="margin:0 0 28px;font-size:15px;color:#434655;line-height:1.6;">{body}</p>
                      <table width="100%" cellpadding="0" cellspacing="0">
                        <tr><td align="center" style="padding:8px 0 24px;">
                          <a href="{dashboardUrl}"
                             style="display:inline-block;background:#004ac6;color:#ffffff;font-size:15px;font-weight:600;text-decoration:none;padding:14px 36px;border-radius:10px;">
                            {cta}
                          </a>
                        </td></tr>
                      </table>
                      <hr style="border:none;border-top:1px solid #e7e8ea;margin:24px 0;">
                      <p style="margin:0;font-size:12px;color:#8a8fa3;line-height:1.6;">
                        <a href="mailto:support@streamcircle.app" style="color:#004ac6;">support@streamcircle.app</a>
                      </p>
                    </td></tr>
                    <tr><td style="padding:20px 40px;background:#f8f9fb;border-top:1px solid #e7e8ea;text-align:center;">
                      <p style="margin:0;font-size:12px;color:#8a8fa3;">{footer}</p>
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
