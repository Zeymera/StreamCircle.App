using QRCoder;
using SkiaSharp;
using StreamCircle.App.Domain.Events;

namespace StreamCircle.App.WebApi.Services;

internal static class EventPosterRenderer
{
    private const int W = 800;
    private const int H = 930;
    private const float CoverH = 400f;

    public static byte[] Render(Event ev, string? contentUrl)
    {
        byte[]? qrBytes = GenerateQrBytes(contentUrl);
        return RenderPoster(ev, qrBytes);
    }

    private static byte[]? GenerateQrBytes(string? url)
    {
        if (string.IsNullOrEmpty(url)) return null;
        using var gen  = new QRCodeGenerator();
        using var data = gen.CreateQrCode(url, QRCodeGenerator.ECCLevel.Q);
        using var code = new PngByteQRCode(data);
        return code.GetGraphic(10);
    }

    private static byte[] RenderPoster(Event ev, byte[]? qrBytes)
    {
        using var bitmap = new SKBitmap(W, H);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Black);

        DrawCoverSection(canvas, ev);
        DrawPanelSection(canvas, ev, qrBytes);

        using var image = SKImage.FromBitmap(bitmap);
        using var skData = image.Encode(SKEncodedImageFormat.Png, 95);
        return skData.ToArray();
    }

    private static void DrawCoverSection(SKCanvas canvas, Event ev)
    {
        var coverRect = new SKRect(0, 0, W, CoverH);

        if (ev.CoverImageData is not null)
        {
            using var src = SKBitmap.Decode(ev.CoverImageData);
            if (src is not null)
            {
                // Center-crop to fill cover section
                float srcRatio = (float)src.Width / src.Height;
                float dstRatio = W / CoverH;
                SKRect srcRect;
                if (srcRatio > dstRatio)
                {
                    float scaledW = src.Height * dstRatio;
                    float ox = (src.Width - scaledW) / 2f;
                    srcRect = new SKRect(ox, 0, ox + scaledW, src.Height);
                }
                else
                {
                    float scaledH = src.Width / dstRatio;
                    float oy = (src.Height - scaledH) / 2f;
                    srcRect = new SKRect(0, oy, src.Width, oy + scaledH);
                }
                using var paint = new SKPaint { IsAntialias = true };
                
                canvas.DrawBitmap(src, srcRect, coverRect, new SKSamplingOptions { 
                
                }, paint);
                

                // Subtle gradient overlay at bottom to blend with panel
                using var fade = new SKPaint
                {
                    Shader = SKShader.CreateLinearGradient(
                        new SKPoint(0, CoverH - 80), new SKPoint(0, CoverH),
                        [SKColors.Transparent, SKColor.Parse("#0f172a")],
                        SKShaderTileMode.Clamp),
                    IsAntialias = true
                };
                canvas.DrawRect(new SKRect(0, CoverH - 80, W, CoverH), fade);
                return;
            }
        }

        // No cover image — gradient placeholder
        using var bg = new SKPaint
        {
            Shader = SKShader.CreateLinearGradient(
                new SKPoint(0, 0), new SKPoint(W, CoverH),
                [SKColor.Parse("#1e293b"), SKColor.Parse("#0f172a")],
                SKShaderTileMode.Clamp),
            IsAntialias = true
        };
        canvas.DrawRect(coverRect, bg);

        // Show event header on gradient background when there's no cover
        using var face = SKTypeface.FromFamilyName("Arial", SKFontStyle.Bold);
        using var font = new SKFont(face, 38);
        using var paint2 = new SKPaint { Color = SKColors.White, IsAntialias = true };
        var lines = WordWrapCentered(ev.EventHeader, W - 80, font);
        float y = CoverH / 2f - (lines.Count - 1) * 50f / 2f;
        foreach (var line in lines)
        {
            canvas.DrawText(line, W / 2f, y, SKTextAlign.Center, font, paint2);
            y += 50f;
        }
    }

    private static void DrawPanelSection(SKCanvas canvas, Event ev, byte[]? qrBytes)
    {
        // Dark gradient panel
        using var panelBg = new SKPaint
        {
            Shader = SKShader.CreateLinearGradient(
                new SKPoint(0, CoverH), new SKPoint(0, H),
                [SKColor.Parse("#0f172a"), SKColor.Parse("#1e293b")],
                SKShaderTileMode.Clamp),
            IsAntialias = true
        };
        canvas.DrawRect(new SKRect(0, CoverH, W, H), panelBg);

        using var boldFace   = SKTypeface.FromFamilyName("Arial", SKFontStyle.Bold);
        using var normalFace = SKTypeface.FromFamilyName("Arial", SKFontStyle.Normal);
        var accent = SKColor.Parse("#60a5fa");

        float y = CoverH + 50f;

        // Event header
        using var headerFont  = new SKFont(boldFace, 32);
        using var headerPaint = new SKPaint { Color = SKColors.White, IsAntialias = true };
        canvas.DrawText(Truncate(ev.EventHeader, headerFont, W - 80), W / 2f, y, SKTextAlign.Center, headerFont, headerPaint);
        y += 46f;

        // Event name
        using var nameFont  = new SKFont(normalFace, 18);
        using var namePaint = new SKPaint { Color = SKColors.White.WithAlpha(160), IsAntialias = true };
        canvas.DrawText(Truncate(ev.Name, nameFont, W - 80), W / 2f, y, SKTextAlign.Center, nameFont, namePaint);
        y += 32f;

        // Date
        using var detailFont  = new SKFont(normalFace, 14);
        using var detailPaint = new SKPaint { Color = accent, IsAntialias = true };
        canvas.DrawText(
            ev.DateTime.ToString("dddd, dd MMMM yyyy · HH:mm",
                System.Globalization.CultureInfo.InvariantCulture),
            W / 2f, y, SKTextAlign.Center, detailFont, detailPaint);
        y += 26f;

        // Address
        if (!string.IsNullOrEmpty(ev.Address))
        {
            canvas.DrawText(Truncate(ev.Address, detailFont, W - 80), W / 2f, y, SKTextAlign.Center, detailFont, detailPaint);
            y += 26f;
        }

        y += 28f; // gap before QR

        // QR code
        if (qrBytes is not null)
        {
            using var qrBitmap = SKBitmap.Decode(qrBytes);
            if (qrBitmap is not null)
            {
                const float QrSize = 230f;
                float qrX = (W - QrSize) / 2f;
                var qrRect   = new SKRect(qrX, y, qrX + QrSize, y + QrSize);
                var qrBgRect = new SKRect(qrX - 12, y - 12, qrX + QrSize + 12, y + QrSize + 12);

                using var qrBg = new SKPaint { Color = SKColors.White, IsAntialias = true };
                canvas.DrawRoundRect(qrBgRect, 14, 14, qrBg);
                using var qrPaint = new SKPaint { IsAntialias = true };
                canvas.DrawBitmap(qrBitmap, qrRect, SKSamplingOptions.Default, qrPaint);
                y += QrSize + 20f;
            }
        }

        // Scan instruction
        using var scanFont  = new SKFont(normalFace, 13);
        using var scanPaint = new SKPaint { Color = SKColors.White.WithAlpha(130), IsAntialias = true };
        canvas.DrawText("Scan to upload your photos & videos", W / 2f, y, SKTextAlign.Center, scanFont, scanPaint);
        y += 24f;

        // Branding
        using var brandFont  = new SKFont(normalFace, 11);
        using var brandPaint = new SKPaint { Color = SKColors.White.WithAlpha(70), IsAntialias = true };
        canvas.DrawText("STREAM CIRCLE", W / 2f, y, SKTextAlign.Center, brandFont, brandPaint);
    }

    private static string Truncate(string text, SKFont font, float maxWidth)
    {
        if (font.MeasureText(text) <= maxWidth) return text;
        while (text.Length > 0 && font.MeasureText(text + "…") > maxWidth)
            text = text[..^1];
        return text + "…";
    }

    private static List<string> WordWrapCentered(string text, float maxWidth, SKFont font)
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
}
