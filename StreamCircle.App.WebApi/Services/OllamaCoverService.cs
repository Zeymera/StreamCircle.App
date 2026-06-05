using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using SkiaSharp;
using StreamCircle.App.Domain.AppSettings;
using StreamCircle.App.Domain.Enums;
using StreamCircle.App.Domain.Events;
using StreamCircle.App.WebApi.Services.Abstractions;
using Stripe.Forwarding;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace StreamCircle.App.WebApi.Services;

internal sealed class OllamaCoverService(
    HttpClient httpClient,
    IOptions<OllamaOptions> options,
    IMemoryCache cache,
    ILogger<OllamaCoverService> logger) : IOllamaCoverService
{
    private static readonly JsonSerializerOptions _jsonOpts = new(JsonSerializerDefaults.Web);
    private static readonly TimeSpan _cacheTtl = TimeSpan.FromMinutes(10);

    public async Task<(Guid CacheKey, IReadOnlyList<string> OptionsBase64)> GenerateOptionsAsync(
        Event ev, CancellationToken ct = default)
    {
        logger.LogInformation("Generating 3 AI cover options for event {EventId}.", ev.Id);

        // Sequential, not parallel: Ollama on this small CPU-only server can only
        // process one request at a time (OLLAMA_NUM_PARALLEL=1). Firing three at
        // once just queues them inside Ollama AND chains 3× the per-request
        // cancellation token timeout — sequential gives the same total throughput
        // and keeps each individual request well under the timeout.
        var results = new byte[3][];
        for (int i = 0; i < 3; i++)
            results[i] = await GenerateSingleAsync(ev, ct);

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
        if (!cache.TryGetValue(cacheKey, out byte[][]? options)) return null;
        if (options is null || index < 0 || index >= options.Length) return null;
        return options[index];
    }

    private async Task<byte[]> GenerateSingleAsync(Event ev, CancellationToken ct)
    {
        var theme = await GetThemeAsync(ev, ct);
        logger.LogInformation(
            "Cover option for event {EventId}: {Start}→{End} accent {Accent} \"{Tagline}\".",
            ev.Id, theme.GradientStart, theme.GradientEnd, theme.AccentColor, theme.Tagline);
        return RenderCover(theme, ev);
    }

    // ── Ollama ────────────────────────────────────────────────────────────────

    private async Task<CoverTheme> GetThemeAsync(Event ev, CancellationToken ct)
    {        
        var descriptionLine = string.IsNullOrEmpty(ev.Description) ? "" : $"Description: {ev.Description}";
        // Skip occasion for "Other" — it carries no semantic hint for the model
        var occasionLine    = ev.Occasion == EventOccasion.Other   ? "" : $"Occasion: {ev.Occasion}";
        //var prompt = $$"""
        //    You are a creative event designer. Generate a visual theme for an event cover image.

        //    Event name: {{ev.Name}}
        //    Tagline: {{ev.EventHeader}}
        //    Date: {{ev.DateTime:dddd, dd MMMM yyyy}}
        //    {{occasionLine}}            
        //    {{descriptionLine}}

        //    Respond ONLY with valid JSON in exactly this format, no explanation:
        //    {
        //      "gradient_start": "#hexcolor",
        //      "gradient_end": "#hexcolor",
        //      "accent_color": "#hexcolor",
        //      "tagline": "short creative phrase max 8 words"
        //    }

        //    Pick colors that match the event mood (festive, professional, romantic, etc.).
        //    Use hex colors only. Make the gradient have good contrast with white text.
        //    """;
        var prompt = $$"""
                            You are an expert UI/UX and visual brand designer.

        Your task is to generate a visual theme for an event cover image.

        STRICT RULES:
        - Output ONLY valid JSON
        - No explanations
        - No markdown
        - No extra text before or after JSON
        - Use only double quotes in JSON
        - Always return valid hex colors (#RRGGBB)

        JSON SCHEMA (must follow exactly):
        {
          "style": "short visual style description",
          "colors": ["#hex", "#hex"],
          "accent": "#hex",
          "image_prompt": "detailed image generation prompt for SDXL/Flux",
          "tagline": "short catchy phrase (max 6 words)"
        }

        DESIGN RULES:
        - Colors must match event mood
        - Ensure good contrast between background and text
        - Prefer modern, vibrant, summer-inspired palettes if relevant
        - Image prompt must describe a realistic cover image (not abstract text)
        - Keep style concise (max 6-10 words)

        ---

        EVENT INPUT:
        Name: 2026 Yaz Merhaba Partisi
        Description: Uzun güzel bir yaz partisi olacak. Plajda, güneşin altında, bol müzikli ve eğlenceli bir gün geçireceğiz. Herkes davetli!
        Type: Summer beach corporate party
        """;
        try
        {
            // 120 s per cover: 0.5b on CPU is ~5–15 s after warm-up, but the very
            // first request after a container start still has to load the model
            // into RAM (~10 s) before inference begins. Bumped from 60 s.
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(120));

            var body = new
            {
                model = options.Value.Model,
                messages = new[] {
                new { role = "system",
                                content = """
                    You are a strict JSON generator.
                    Return ONLY valid JSON. No explanations.
                    """ },
                    new{ role = "user", content = prompt }
                    }
                ,
                stream = false,
                format = "json"
            };
            var getResponse = await httpClient.GetFromJsonAsync<OllamaTagsResponse>("/api/tags", ct);
            var response = await httpClient.PostAsJsonAsync("/api/chat", body, _jsonOpts, cts.Token);
            response.EnsureSuccessStatusCode();

            var raw = await response.Content.ReadFromJsonAsync<OllamaGenerateResponse>(_jsonOpts, cts.Token);
            if (string.IsNullOrWhiteSpace(raw?.Response))
            {
                logger.LogWarning("Ollama returned empty response for event {EventId}.", ev.Id);
                return DefaultTheme();
            }

            logger.LogDebug("Ollama raw theme response: {Response}", raw.Response);

            var theme = JsonSerializer.Deserialize<CoverTheme>(raw.Response, _jsonOpts);
            if (theme is null)
            {
                logger.LogWarning("Failed to deserialise Ollama theme JSON for event {EventId}.", ev.Id);
                return DefaultTheme();
            }

            return theme;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Ollama unavailable or timed out for event {EventId} — using default theme.", ev.Id);
            return DefaultTheme();
        }
    }

    private static CoverTheme DefaultTheme() =>
        new("#004ac6", "#001a52", "#60a5fa", string.Empty);

    // ── SkiaSharp rendering ───────────────────────────────────────────────────

    private static byte[] RenderCover(CoverTheme theme, Event ev)
    {
        const int W = 800, H = 400;

        using var bitmap = new SKBitmap(W, H);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Black);

        var gradStart = ParseColor(theme.GradientStart, SKColor.Parse("#004ac6"));
        var gradEnd   = ParseColor(theme.GradientEnd,   SKColor.Parse("#001a52"));
        var accent    = ParseColor(theme.AccentColor,   SKColor.Parse("#60a5fa"));

        // ── Background gradient ──────────────────────────────────────────────
        using (var bg = new SKPaint
        {
            Shader = SKShader.CreateLinearGradient(
                new SKPoint(0, 0), new SKPoint(W, H),
                [gradStart, gradEnd], SKShaderTileMode.Clamp),
            IsAntialias = true
        })
        canvas.DrawRect(SKRect.Create(W, H), bg);

        // ── Decorative circles ───────────────────────────────────────────────
        using (var cp = new SKPaint { Color = accent.WithAlpha(45), IsAntialias = true })
        {
            canvas.DrawCircle(W - 70,  -20, 160, cp);
            canvas.DrawCircle(W - 70,  -20,  90, cp);
            canvas.DrawCircle(30, H + 20, 110, cp);
        }

        // ── Accent bar (left edge) ───────────────────────────────────────────
        using (var bar = new SKPaint { Color = accent, IsAntialias = true })
            canvas.DrawRoundRect(SKRect.Create(60, 120, 180, 4), 2, 2, bar);

        // ── Typefaces ────────────────────────────────────────────────────────
        using var boldFace   = SKTypeface.FromFamilyName("Arial", SKFontStyle.Bold);
        using var normalFace = SKTypeface.FromFamilyName("Arial", SKFontStyle.Normal);
        using var italicFace = SKTypeface.FromFamilyName("Arial", SKFontStyle.Italic);

        // ── Branding label (top-left) ────────────────────────────────────────
        using var brandFont  = new SKFont(normalFace, 11);
        using var brandPaint = new SKPaint { Color = SKColors.White.WithAlpha(140), IsAntialias = true };
        canvas.DrawText("STREAM CIRCLE", 60, 44, SKTextAlign.Left, brandFont, brandPaint);

        // ── Event header (main title) ────────────────────────────────────────
        using var headerFont  = new SKFont(boldFace, 44);
        using var headerPaint = new SKPaint { Color = SKColors.White, IsAntialias = true };

        var headerLines = WordWrap(ev.EventHeader, W - 120 - 200, headerFont);
        var y = 175f;
        foreach (var line in headerLines)
        {
            canvas.DrawText(line, 60, y, SKTextAlign.Left, headerFont, headerPaint);
            y += 54;
        }
        y += 6;

        // ── Event name ───────────────────────────────────────────────────────
        using var nameFont  = new SKFont(normalFace, 20);
        using var namePaint = new SKPaint { Color = SKColors.White.WithAlpha(190), IsAntialias = true };
        canvas.DrawText(Truncate(ev.Name, nameFont, W - 180), 60, y, SKTextAlign.Left, nameFont, namePaint);
        y += 32;

        // ── Date ─────────────────────────────────────────────────────────────
        using var detailFont  = new SKFont(normalFace, 15);
        using var detailPaint = new SKPaint { Color = accent, IsAntialias = true };
        canvas.DrawText(ev.DateTime.ToString("dddd, dd MMMM yyyy · HH:mm", System.Globalization.CultureInfo.InvariantCulture),
            60, y, SKTextAlign.Left, detailFont, detailPaint);
        y += 24;

        // ── Location ─────────────────────────────────────────────────────────
        if (!string.IsNullOrEmpty(ev.Address))
            canvas.DrawText(Truncate(ev.Address, detailFont, W - 180),
                60, y, SKTextAlign.Left, detailFont, detailPaint);

        // ── AI tagline (bottom) ───────────────────────────────────────────────
        if (!string.IsNullOrWhiteSpace(theme.Tagline))
        {
            using var tagFont  = new SKFont(italicFace, 13);
            using var tagPaint = new SKPaint { Color = SKColors.White.WithAlpha(110), IsAntialias = true };
            canvas.DrawText(theme.Tagline, 60, H - 22, SKTextAlign.Left, tagFont, tagPaint);
        }

        // ── Encode ───────────────────────────────────────────────────────────
        using var image = SKImage.FromBitmap(bitmap);
        using var data  = image.Encode(SKEncodedImageFormat.Jpeg, 92);
        return data.ToArray();
    }

    private static List<string> WordWrap(string text, float maxWidth, SKFont font)
    {
        var lines = new List<string>();
        var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var line  = string.Empty;

        foreach (var word in words)
        {
            var candidate = line.Length == 0 ? word : $"{line} {word}";
            if (font.MeasureText(candidate) <= maxWidth)
            {
                line = candidate;
            }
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

    private sealed record OllamaGenerateResponse(
        [property: JsonPropertyName("response")] string? Response);

    private sealed record OllamaTagsResponse(
        [property: JsonPropertyName("tags")] string[] Tags);
    private sealed record CoverTheme(
        [property: JsonPropertyName("gradient_start")] string GradientStart,
        [property: JsonPropertyName("gradient_end")]   string GradientEnd,
        [property: JsonPropertyName("accent_color")]   string AccentColor,
        [property: JsonPropertyName("tagline")]        string Tagline);
}
