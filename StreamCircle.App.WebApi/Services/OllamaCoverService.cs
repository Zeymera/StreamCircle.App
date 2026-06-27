using Microsoft.Extensions.Caching.Memory;
using SkiaSharp;
using StreamCircle.App.Domain.Enums;
using StreamCircle.App.Domain.Events;
using StreamCircle.App.WebApi.Services.Abstractions;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace StreamCircle.App.WebApi.Services;

internal sealed class OllamaCoverService(
    HttpClient httpClient,
    IConfiguration configuration,
    IMemoryCache cache,
    ILogger<OllamaCoverService> logger) : IOllamaCoverService
{
    private static readonly JsonSerializerOptions _jsonOpts = new(JsonSerializerDefaults.Web);
    private static readonly TimeSpan _cacheTtl = TimeSpan.FromMinutes(10);

    public async Task<(Guid CacheKey, IReadOnlyList<string> OptionsBase64)> GenerateOptionsAsync(
        Event ev, CancellationToken ct = default)
    {
        logger.LogInformation("Generating 3 AI cover options for event {EventId}.", ev.Id);

        // Sequential: Ollama on CPU can only process one request at a time.
        var results = new byte[3][];
        for (int i = 0; i < 3; i++)
            results[i] = await GenerateSingleAsync(ev, i, ct);

        var cacheKey = Guid.NewGuid();
        cache.Set(cacheKey, results, _cacheTtl);

        var previews = results
            .Select(b => $"data:image/jpeg;base64,{Convert.ToBase64String(b)}")
            .ToList();

        logger.LogInformation(
            "3 AI covers generated for event {EventId}, cached as {CacheKey}.", ev.Id, cacheKey);

        return (cacheKey, previews);
    }

    public byte[]? GetCachedOption(Guid cacheKey, int index)
    {
        if (!cache.TryGetValue(cacheKey, out byte[][]? opts)) return null;
        if (opts is null || index < 0 || index >= opts.Length) return null;
        return opts[index];
    }

    private async Task<byte[]> GenerateSingleAsync(Event ev, int variant, CancellationToken ct)
    {
        var theme = await GetThemeAsync(ev, ct);
        logger.LogInformation(
            "Cover variant {Variant} for event {EventId}: colors [{Start}→{End}] accent {Accent} \"{Tagline}\".",
            variant, ev.Id, theme.GradientStart, theme.GradientEnd, theme.AccentColor, theme.Tagline);
        return RenderCover(theme, ev, variant);
    }

    // ── Ollama ────────────────────────────────────────────────────────────────

    private async Task<CoverTheme> GetThemeAsync(Event ev, CancellationToken ct)
    {
        var occasionHint = ev.Occasion == EventOccasion.Other
            ? ""
            : $"\nOccasion type: {ev.Occasion}";
        var descriptionHint = string.IsNullOrWhiteSpace(ev.Description)
            ? ""
            : $"\nDescription: {ev.Description}";
        var occasionTone = OccasionToneHint(ev.Occasion);

        // Strip reasoning-model artefacts (<think>…</think>, markdown fences) before JSON parse.
#pragma warning disable CA1307, CA1865
        static string? ExtractJson(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;
            var idx = raw.LastIndexOf("</think>", StringComparison.OrdinalIgnoreCase);
            if (idx >= 0) raw = raw[(idx + 8)..].Trim();
            if (raw.StartsWith("```", StringComparison.Ordinal))
            {
                var nl  = raw.IndexOf('\n');
                var end = raw.LastIndexOf("```", StringComparison.Ordinal);
                if (nl >= 0 && end > nl) raw = raw[(nl + 1)..end].Trim();
            }
            var start = raw.IndexOf('{');
            var stop  = raw.LastIndexOf('}');
            return start >= 0 && stop > start ? raw[start..(stop + 1)] : raw;
        }
#pragma warning restore CA1307, CA1865

        var prompt = $$"""
            You are an expert visual brand designer and creative copywriter.
            Generate a cover image theme AND a powerful slogan for this event.

            Event name: {{ev.Name}}
            Event header: {{ev.EventHeader}}{{occasionHint}}{{descriptionHint}}
            Date: {{ev.DateTime:dddd, dd MMMM yyyy}}

            Return ONLY valid JSON, no explanation, no markdown:
            {
              "colors": ["#startHex", "#endHex"],
              "accent": "#accentHex",
              "tagline": "powerful slogan here"
            }

            Color rules:
            - colors[0] is gradient start, colors[1] is gradient end
            - Both must be dark enough for white text to be clearly readable
            - accent is a vibrant complementary highlight color
            - Never use plain blue (#0000ff or similar) unless the occasion demands it

            Tagline rules:
            - MUST be written in the SAME LANGUAGE as the event name and description
            - Max 7 words
            - Tone: {{occasionTone}}
            - Make it emotional, poetic, and unique to THIS specific event
            - Avoid generic phrases like "Join us" or "Welcome to" or "Celebrate with us"
            - Think: what feeling does this event create? Capture THAT in the slogan
            """;

        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(120));

            var body = new
            {
                model = configuration["OLLAMA_QWEN3_MODEL"] ?? "qwen3:1.7b",
                messages = new[]
                {
                    new { role = "system", content = "You are a strict JSON generator. Return ONLY valid JSON. No explanations, no markdown." },
                    new { role = "user",   content = prompt }
                },
                stream = false,
                format = "json",
                think = false
            };

            var response = await httpClient.PostAsJsonAsync("/api/chat", body, _jsonOpts, cts.Token);
            response.EnsureSuccessStatusCode();

            // /api/chat returns: { "message": { "role": "assistant", "content": "..." } }
            var raw = await response.Content.ReadFromJsonAsync<OllamaChatResponse>(_jsonOpts, cts.Token);
            var content = raw?.Message?.Content;

            if (string.IsNullOrWhiteSpace(content))
            {
                logger.LogWarning("Ollama returned empty content for event {EventId}.", ev.Id);
                return OccasionTheme(ev.Occasion);
            }

            logger.LogDebug("Ollama raw theme response for {EventId}: {Content}", ev.Id, content);

            var json  = ExtractJson(content);
            if (json is null)
            {
                logger.LogWarning("ExtractJson returned null for event {EventId}.", ev.Id);
                return OccasionTheme(ev.Occasion);
            }

            var theme = JsonSerializer.Deserialize<CoverTheme>(json, _jsonOpts);
            if (theme is null)
            {
                logger.LogWarning("Failed to deserialise Ollama theme for event {EventId}.", ev.Id);
                return OccasionTheme(ev.Occasion);
            }

            // Validate hex colors — fall back to occasion palette if Ollama gave garbage
            if (!IsValidHex(theme.Colors?.ElementAtOrDefault(0)) ||
                !IsValidHex(theme.Colors?.ElementAtOrDefault(1)))
            {
                var fallback = OccasionTheme(ev.Occasion);
                return theme with { Colors = [fallback.GradientStart, fallback.GradientEnd] };
            }

            return theme;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Ollama unavailable for event {EventId} — using occasion theme.", ev.Id);
            return OccasionTheme(ev.Occasion);
        }
    }

    private static string OccasionToneHint(EventOccasion occasion) => occasion switch
    {
        EventOccasion.Wedding     => "romantic, timeless, elegant, heartfelt",
        EventOccasion.Engagement  => "romantic, hopeful, intimate, joyful",
        EventOccasion.Birthday    => "playful, celebratory, fun, warm",
        EventOccasion.Party       => "energetic, exciting, vibrant, bold",
        EventOccasion.Concert     => "electric, powerful, loud, passionate",
        EventOccasion.Graduation  => "proud, inspiring, hopeful, triumphant",
        EventOccasion.Corporate   => "professional, modern, sharp, confident",
        EventOccasion.Conference  => "insightful, professional, forward-thinking",
        EventOccasion.Anniversary => "sentimental, warm, nostalgic, loving",
        EventOccasion.BabyShower  => "soft, joyful, tender, sweet",
        EventOccasion.Festival    => "festive, cultural, vibrant, communal",
        _                         => "warm, inviting, memorable, genuine",
    };

    // Occasion-specific palettes used as fallback when Ollama is unavailable
    // or returns invalid colors. Dark gradients ensure white text readability.
    private static CoverTheme OccasionTheme(EventOccasion occasion) => occasion switch
    {
        EventOccasion.Wedding     => new(["#2d1b69", "#8b4a6b"], "#f9c5d1", "Two souls, one forever"),
        EventOccasion.Engagement  => new(["#831843", "#9f1239"], "#fda4af", "Where love says yes"),
        EventOccasion.Birthday    => new(["#4c1d95", "#1d4ed8"], "#a78bfa", "Another year, more joy"),
        EventOccasion.Party       => new(["#be185d", "#c2410c"], "#fbbf24", "Tonight we celebrate"),
        EventOccasion.Concert     => new(["#09090b", "#18181b"], "#e879f9", "Feel every beat"),
        EventOccasion.Graduation  => new(["#1e3a5f", "#064e3b"], "#34d399", "The beginning of everything"),
        EventOccasion.Corporate   => new(["#0f172a", "#1e293b"], "#38bdf8", "Ideas that shape tomorrow"),
        EventOccasion.Conference  => new(["#1e1b4b", "#0f172a"], "#818cf8", "Knowledge in every moment"),
        EventOccasion.Anniversary => new(["#4a044e", "#831843"], "#f0abfc", "Years of beautiful memories"),
        EventOccasion.BabyShower  => new(["#1e40af", "#4c1d95"], "#93c5fd", "New love is on its way"),
        EventOccasion.Festival    => new(["#78350f", "#7c2d12"], "#fcd34d", "Celebrate together"),
        _                         => new(["#1e293b", "#0f172a"], "#60a5fa", "Moments worth remembering"),
    };

    private static bool IsValidHex(string? value) =>
        !string.IsNullOrWhiteSpace(value) && SKColor.TryParse(
            value.StartsWith('#') ? value : "#" + value, out _);

    // ── SkiaSharp rendering ───────────────────────────────────────────────────

    private static byte[] RenderCover(CoverTheme theme, Event ev, int variant)
    {
        const int W = 800, H = 400;

        using var bitmap = new SKBitmap(W, H);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Black);

        var gradStart = ParseColor(theme.GradientStart, SKColor.Parse("#1e293b"));
        var gradEnd   = ParseColor(theme.GradientEnd,   SKColor.Parse("#0f172a"));
        var accent    = ParseColor(theme.AccentColor,   SKColor.Parse("#60a5fa"));

        switch (variant % 3)
        {
            case 0: DrawVariantSweep(canvas, W, H, gradStart, gradEnd, accent); break;
            case 1: DrawVariantDiagonal(canvas, W, H, gradStart, gradEnd, accent); break;
            case 2: DrawVariantSplit(canvas, W, H, gradStart, gradEnd, accent); break;
        }

        DrawText(canvas, theme, ev, W, accent, variant);

        using var image = SKImage.FromBitmap(bitmap);
        using var data  = image.Encode(SKEncodedImageFormat.Jpeg, 92);
        return data.ToArray();
    }

    // Variant 0: Radial sweep gradient + decorative arcs
    private static void DrawVariantSweep(SKCanvas c, int W, int H, SKColor start, SKColor end, SKColor accent)
    {
        using var bg = new SKPaint
        {
            Shader = SKShader.CreateLinearGradient(
                new SKPoint(0, 0), new SKPoint(W, H),
                [start, end], SKShaderTileMode.Clamp),
            IsAntialias = true
        };
        c.DrawRect(SKRect.Create(W, H), bg);

        // Large translucent circles
        using var cp = new SKPaint { Color = accent.WithAlpha(35), IsAntialias = true, Style = SKPaintStyle.Fill };
        c.DrawCircle(W - 60, -30, 200, cp);
        c.DrawCircle(W - 60, -30, 110, cp);
        c.DrawCircle(40, H + 30, 140, cp);

        // Accent bar
        using var bar = new SKPaint { Color = accent, IsAntialias = true };
        c.DrawRoundRect(SKRect.Create(60, 130, 200, 4), 2, 2, bar);
    }

    // Variant 1: Diagonal gradient + dot grid pattern
    private static void DrawVariantDiagonal(SKCanvas c, int W, int H, SKColor start, SKColor end, SKColor accent)
    {
        using var bg = new SKPaint
        {
            Shader = SKShader.CreateLinearGradient(
                new SKPoint(W, 0), new SKPoint(0, H),
                [start, end], SKShaderTileMode.Clamp),
            IsAntialias = true
        };
        c.DrawRect(SKRect.Create(W, H), bg);

        // Dot grid overlay (right side)
        using var dotPaint = new SKPaint { Color = accent.WithAlpha(40), IsAntialias = true };
        for (int row = 0; row < 8; row++)
            for (int col = 0; col < 6; col++)
                c.DrawCircle(W - 40 - col * 28, 40 + row * 44, 3, dotPaint);

        // Bottom accent strip
        using var strip = new SKPaint
        {
            Shader = SKShader.CreateLinearGradient(
                new SKPoint(0, 0), new SKPoint(W, 0),
                [accent.WithAlpha(0), accent.WithAlpha(180), accent.WithAlpha(0)],
                SKShaderTileMode.Clamp),
            IsAntialias = true
        };
        c.DrawRect(SKRect.Create(0, H - 5, W, 5), strip);

        // Left accent bar
        using var bar = new SKPaint { Color = accent, IsAntialias = true };
        c.DrawRoundRect(SKRect.Create(56, 125, 6, 150), 3, 3, bar);
    }

    // Variant 2: Bold split — solid block + gradient right panel
    private static void DrawVariantSplit(SKCanvas c, int W, int H, SKColor start, SKColor end, SKColor accent)
    {
        // Full background
        using var bg = new SKPaint { Color = start, IsAntialias = true };
        c.DrawRect(SKRect.Create(W, H), bg);

        // Right decorative panel
        using var panel = new SKPaint
        {
            Shader = SKShader.CreateLinearGradient(
                new SKPoint(W / 2f, 0), new SKPoint(W, H),
                [end.WithAlpha(0), end], SKShaderTileMode.Clamp),
            IsAntialias = true
        };
        c.DrawRect(SKRect.Create(W / 2f, 0, W / 2f, H), panel);

        // Geometric accent diamond
        using var diamond = new SKPaint { Color = accent.WithAlpha(50), IsAntialias = true };
        using var path = new SKPath();
        using SKPathBuilder pathBuilder = new(path);
        pathBuilder.MoveTo(W - 80, 20);
        pathBuilder.LineTo(W - 20, H / 2f);
        pathBuilder.LineTo(W - 80, H - 20);
        pathBuilder.LineTo(W - 140, H / 2f);
        pathBuilder.Close();        
        c.DrawPath(path, diamond);

        // Top accent line
        using var line = new SKPaint { Color = accent, IsAntialias = true, StrokeWidth = 3, Style = SKPaintStyle.Stroke };
        c.DrawLine(60, 105, 260, 105, line);
    }

    // ── Text layer (shared across all variants) ───────────────────────────────

    private static void DrawText(SKCanvas c, CoverTheme theme, Event ev, int W, SKColor accent, int variant)
    {
        using var boldFace   = SKTypeface.FromFamilyName("Arial", SKFontStyle.Bold);
        using var normalFace = SKTypeface.FromFamilyName("Arial", SKFontStyle.Normal);
        using var italicFace = SKTypeface.FromFamilyName("Arial", SKFontStyle.Italic);

        float textX = variant == 2 ? 55f : 60f;
        float maxW  = variant == 2 ? W / 2f - 80 : W - 140;

        // Branding label
        using var brandFont  = new SKFont(normalFace, 11);
        using var brandPaint = new SKPaint { Color = SKColors.White.WithAlpha(130), IsAntialias = true };
        c.DrawText("STREAM CIRCLE", textX, 46, SKTextAlign.Left, brandFont, brandPaint);

        // AI tagline / slogan (below brand, before event header)
        if (!string.IsNullOrWhiteSpace(theme.Tagline))
        {
            using var sloganFont  = new SKFont(italicFace, 15);
            using var sloganPaint = new SKPaint { Color = accent.WithAlpha(220), IsAntialias = true };
            c.DrawText(Truncate(theme.Tagline, sloganFont, maxW + 60), textX, 76, SKTextAlign.Left, sloganFont, sloganPaint);
        }

        // Event header (main title)
        using var headerFont  = new SKFont(boldFace, 42);
        using var headerPaint = new SKPaint { Color = SKColors.White, IsAntialias = true };

        var headerLines = WordWrap(ev.EventHeader, maxW, headerFont);
        var y = 160f;
        foreach (var line in headerLines)
        {
            c.DrawText(line, textX, y, SKTextAlign.Left, headerFont, headerPaint);
            y += 52;
        }
        y += 8;

        // Event name
        using var nameFont  = new SKFont(normalFace, 19);
        using var namePaint = new SKPaint { Color = SKColors.White.WithAlpha(180), IsAntialias = true };
        c.DrawText(Truncate(ev.Name, nameFont, maxW + 20), textX, y, SKTextAlign.Left, nameFont, namePaint);
        y += 30;

        // Date + location
        using var detailFont  = new SKFont(normalFace, 14);
        using var detailPaint = new SKPaint { Color = accent, IsAntialias = true };
        c.DrawText(
            ev.DateTime.ToString("dddd, dd MMMM yyyy · HH:mm", System.Globalization.CultureInfo.InvariantCulture),
            textX, y, SKTextAlign.Left, detailFont, detailPaint);
        y += 22;

        if (!string.IsNullOrEmpty(ev.Address))
            c.DrawText(Truncate(ev.Address, detailFont, maxW + 20),
                textX, y, SKTextAlign.Left, detailFont, detailPaint);
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static List<string> WordWrap(string text, float maxWidth, SKFont font)
    {
        var lines = new List<string>();
        var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var line  = string.Empty;

        foreach (var word in words)
        {
            var candidate = line.Length == 0 ? word : $"{line} {word}";
            if (font.MeasureText(candidate) <= maxWidth)
                line = candidate;
            else
            {
                if (line.Length > 0) lines.Add(line);
                line = word;
            }
        }

        if (line.Length > 0) lines.Add(line);
        return lines;
    }

    private static string Truncate(string text, SKFont font, float maxWidth)
    {
        if (font.MeasureText(text) <= maxWidth) return text;
        while (text.Length > 0 && font.MeasureText(text + "…") > maxWidth)
            text = text[..^1];
        return text + "…";
    }

    private static SKColor ParseColor(string? hex, SKColor fallback)
    {
        if (string.IsNullOrWhiteSpace(hex)) return fallback;
        var normalized = hex.StartsWith('#') ? hex : "#" + hex;
        return SKColor.TryParse(normalized, out var parsed) ? parsed : fallback;
    }

    // ── DTOs ──────────────────────────────────────────────────────────────────

    private sealed record OllamaChatResponse(
        [property: JsonPropertyName("message")] OllamaMessage? Message);

    private sealed record OllamaMessage(
        [property: JsonPropertyName("content")] string? Content);

    private sealed record CoverTheme(
        [property: JsonPropertyName("colors")]  List<string>? Colors,
        [property: JsonPropertyName("accent")]  string?       Accent,
        [property: JsonPropertyName("tagline")] string        Tagline)
    {
        public string GradientStart => Colors?.ElementAtOrDefault(0) ?? "#1e293b";
        public string GradientEnd   => Colors?.ElementAtOrDefault(1) ?? "#0f172a";
        public string AccentColor   => Accent ?? "#60a5fa";
    }
}
