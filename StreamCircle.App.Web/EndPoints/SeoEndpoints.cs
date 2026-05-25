using System.Text;

namespace StreamCircle.App.Web.EndPoints;

internal static class SeoEndpoints
{
    // Public, indexable pages. Anything behind auth, transactional (reset-password),
    // or per-resource (upload/{eventCode}, gallery/{token}) is intentionally excluded.
    private static readonly (string Path, string ChangeFreq, string Priority)[] _publicPages =
    [
        ("/",                "weekly",  "1.0"),
        ("/pricing",         "weekly",  "0.9"),
        ("/contact",         "monthly", "0.7"),
        ("/support",         "monthly", "0.6"),
        ("/login",           "yearly",  "0.5"),
        ("/register",        "yearly",  "0.7"),
        ("/privacy-policy",  "yearly",  "0.3"),
        ("/cookie-policy",   "yearly",  "0.3"),
        ("/data-deletion",   "yearly",  "0.3"),
    ];

    public static IEndpointRouteBuilder MapSeoEndpoints(this IEndpointRouteBuilder app)
    {
        // /sitemap.xml — per-domain (scheme + host pulled from the request, so the
        // same handler serves correct URLs for streamcircle.app, streamcircle.nl,
        // and anindapaylas.tr).
        app.MapGet("/sitemap.xml", (HttpContext ctx) =>
        {
            var baseUrl = $"{ctx.Request.Scheme}://{ctx.Request.Host}";
            var today   = DateTime.UtcNow.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

            var sb = new StringBuilder(2048);
            sb.Append("""<?xml version="1.0" encoding="UTF-8"?>""").Append('\n');
            sb.Append("""<urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">""").Append('\n');
            foreach (var (path, changefreq, priority) in _publicPages)
            {
                sb.Append("  <url>\n");
                sb.Append("    <loc>").Append(baseUrl).Append(path).Append("</loc>\n");
                sb.Append("    <lastmod>").Append(today).Append("</lastmod>\n");
                sb.Append("    <changefreq>").Append(changefreq).Append("</changefreq>\n");
                sb.Append("    <priority>").Append(priority).Append("</priority>\n");
                sb.Append("  </url>\n");
            }
            sb.Append("</urlset>\n");

            return Results.Content(sb.ToString(), "application/xml; charset=utf-8");
        }).AllowAnonymous();

        // /robots.txt — points crawlers at the sitemap and keeps them out of
        // auth-only or per-resource areas.
        app.MapGet("/robots.txt", (HttpContext ctx) =>
        {
            var baseUrl = $"{ctx.Request.Scheme}://{ctx.Request.Host}";
            var body = $"""
                User-agent: *
                Disallow: /dashboard
                Disallow: /profile
                Disallow: /events
                Disallow: /upload/
                Disallow: /gallery/
                Disallow: /reset-password
                Disallow: /forgot-password
                Disallow: /culture/set
                Disallow: /api/

                Sitemap: {baseUrl}/sitemap.xml
                """;
            return Results.Content(body, "text/plain; charset=utf-8");
        }).AllowAnonymous();

        return app;
    }
}
