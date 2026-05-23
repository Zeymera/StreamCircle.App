namespace StreamCircle.App.WebApi.Services.Emails;

internal static class WelcomeEmailTemplate
{
    internal static (string Subject, string HtmlBody) Build(string firstName, string langCode, string baseUrl)
    {
        var (subject, greeting, body, subtext, features, buttonText, footer) = langCode switch
        {
            "tr" => (
                Subject:    "Stream Circle'a hoş geldiniz",
                Greeting:   $"Merhaba {firstName},",
                Body:       "Hesabınız başarıyla oluşturuldu! Stream Circle'ı kullanmaya başlamaya hazırız.",
                Subtext:    "Etkinliklerinizi yönetin, dosyaları güvenli bir şekilde paylaşın ve gerçek zamanlı istatistikler alın.",
                Features:   new[] { "📸 Sınırsız fotoğraf ve video yüklemesi", "🔒 Güvenli paylaşım bağlantıları", "📊 Etkinlik istatistikleri ve analitik", "⚡ İnstant canlı akış görüntüleme" },
                ButtonText: "Ilk Etkinliğimi Oluştur",
                Footer:     "© 2026 Stream Circle. Tüm hakları saklıdır."
            ),
            "nl" => (
                Subject:    "Welkom bij Stream Circle",
                Greeting:   $"Hoi {firstName},",
                Body:       "Uw account is succesvol aangemaakt! We zijn klaar om Stream Circle met u te gebruiken.",
                Subtext:    "Beheer uw evenementen, deel bestanden veilig en ontvang realtime statistieken.",
                Features:   new[] { "📸 Onbeperkt foto's en video's uploaden", "🔒 Beveiligde deelingslinks", "📊 Evenementstatistieken en analyses", "⚡ Instant live feed weergave" },
                ButtonText: "Mijn eerste evenement maken",
                Footer:     "© 2026 Stream Circle. Alle rechten voorbehouden."
            ),
            _ => (
                Subject:    "Welcome to Stream Circle",
                Greeting:   $"Hi {firstName},",
                Body:       "Your account has been successfully created! We're ready to get you started with Stream Circle.",
                Subtext:    "Manage your events, share files securely, and get real-time analytics.",
                Features:   new[] { "📸 Unlimited photo and video uploads", "🔒 Secure sharing links", "📊 Event statistics and analytics", "⚡ Instant live feed viewing" },
                ButtonText: "Create My First Event",
                Footer:     "© 2026 Stream Circle. All rights reserved."
            )
        };

        var featuresList = string.Join("", features.Select(f =>
            $"""
            <tr>
              <td style="padding:12px 0;border-bottom:1px solid #e7e8ea;">
                <p style="margin:0;font-size:14px;color:#434655;">{f}</p>
              </td>
            </tr>
            """));

        // Ensure baseUrl doesn't have trailing slash for consistent URL building
        var cleanBaseUrl = baseUrl.TrimEnd('/');
        var dashboardUrl = $"{cleanBaseUrl}/dashboard";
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
                        <p style="margin:0 0 8px;font-size:15px;color:#434655;line-height:1.6;">{body}</p>
                        <p style="margin:0 0 28px;font-size:13px;color:#8a8fa3;line-height:1.6;">{subtext}</p>

                        <table width="100%" cellpadding="0" cellspacing="0">
                          <tr>
                            <td align="center" style="padding:8px 0 32px;">
                              <a href="{dashboardUrl}"
                                 style="display:inline-block;background:#004ac6;color:#ffffff;font-size:15px;font-weight:600;text-decoration:none;padding:14px 36px;border-radius:10px;">
                                {buttonText}
                              </a>
                            </td>
                          </tr>
                        </table>

                        <p style="margin:0 0 12px;font-size:13px;font-weight:600;color:#191c1e;">✨ {(langCode == "tr" ? "Özellikler" : langCode == "nl" ? "Functies" : "Features")}</p>
                        <table width="100%" cellpadding="0" cellspacing="0" style="margin-bottom:24px;">
                          {featuresList}
                        </table>

                        <hr style="border:none;border-top:1px solid #e7e8ea;margin:28px 0;">

                        <p style="margin:0;font-size:12px;color:#8a8fa3;line-height:1.6;">
                          {(langCode == "tr" ? "Sorularınız mı var?" : langCode == "nl" ? "Vragen?" : "Questions?")}
                          {(langCode == "tr" ? "İletişim kurmaktan çekinmeyin" : langCode == "nl" ? "Aarzel niet om contact op te nemen" : "Feel free to reach out")} -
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
