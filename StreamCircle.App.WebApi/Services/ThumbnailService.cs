using SkiaSharp;
using StreamCircle.App.WebApi.Services.Abstractions;

namespace StreamCircle.App.WebApi.Services;

internal sealed class ThumbnailService(ILogger<ThumbnailService> logger) : IThumbnailService
{
    private const int MaxDimension = 400;

    private static readonly HashSet<string> _supportedMime =
    [
        "image/jpeg", "image/jpg", "image/png", "image/gif",
        "image/webp", "image/heic", "image/heif",
    ];

    public async Task<MemoryStream?> GenerateAsync(Stream source, string mimeType, CancellationToken ct)
    {
        var mime = mimeType.ToLowerInvariant().Split(';')[0].Trim();
        var isHeic = mime is "image/heic" or "image/heif";

        if (!_supportedMime.Contains(mime))
        {
            logger.LogWarning("[Thumbnail] Unsupported MIME type '{Mime}' — skipping.", mime);
            return null;
        }

        logger.LogInformation("[Thumbnail] Starting generation for MIME '{Mime}' (isHeic={IsHeic}).", mime, isHeic);

        try
        {
            var buffer = new MemoryStream();
            await source.CopyToAsync(buffer, ct);
            buffer.Position = 0;
            logger.LogInformation("[Thumbnail] Buffered {Bytes} bytes from source.", buffer.Length);

            return await Task.Run(() =>
            {
                logger.LogInformation("[Thumbnail] Calling SKCodec.Create for MIME '{Mime}'.", mime);
                using var codec = SKCodec.Create(buffer);
                if (codec is null)
                {
                    logger.LogWarning("[Thumbnail] SKCodec.Create returned null for MIME '{Mime}'. " +
                        "HEIC requires libheif1 on Linux — check 'apt list --installed | grep heif' in container.", mime);
                    return null;
                }

                logger.LogInformation("[Thumbnail] SKCodec created — format={Format} origin={Origin}.",
                    codec.EncodedFormat, codec.EncodedOrigin);

                var origin = codec.EncodedOrigin;
                using var src = SKBitmap.Decode(codec);
                if (src is null)
                {
                    logger.LogWarning("[Thumbnail] SKBitmap.Decode returned null for MIME '{Mime}'.", mime);
                    return null;
                }

                logger.LogInformation("[Thumbnail] Decoded bitmap {W}x{H}. Applying orientation and resizing.", src.Width, src.Height);

                using var oriented = ApplyOrientation(src, origin);
                using var resized  = Resize(oriented);

                using var skImage = SKImage.FromBitmap(resized);
                using var encoded = skImage.Encode(SKEncodedImageFormat.Jpeg, 82);

                var output = new MemoryStream();
                encoded.SaveTo(output);
                output.Position = 0;

                logger.LogInformation("[Thumbnail] Generated JPEG thumbnail {Bytes} bytes from '{Mime}'.", output.Length, mime);
                return output;
            }, ct);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "[Thumbnail] Exception during generation for MIME '{Mime}'.", mime);
            return null;
        }
    }

    private static SKBitmap Resize(SKBitmap src)
    {
        if (src.Width <= MaxDimension && src.Height <= MaxDimension)
            return src.Copy();

        float scale  = Math.Min((float)MaxDimension / src.Width, (float)MaxDimension / src.Height);
        var   info   = new SKImageInfo((int)(src.Width * scale), (int)(src.Height * scale));
        return src.Resize(info, SKSamplingOptions.Default) ?? src.Copy();
    }

    // Applies the EXIF orientation tag so thumbnails are always upright.
    private static SKBitmap ApplyOrientation(SKBitmap src, SKEncodedOrigin origin)
    {
        if (origin is SKEncodedOrigin.Default or SKEncodedOrigin.TopLeft)
            return src.Copy();

        // Rotations 90/270 swap width and height
        bool swapDims = origin is SKEncodedOrigin.LeftBottom or SKEncodedOrigin.RightTop
                                or SKEncodedOrigin.LeftTop   or SKEncodedOrigin.RightBottom;

        var destInfo = swapDims
            ? new SKImageInfo(src.Height, src.Width, src.ColorType, src.AlphaType)
            : new SKImageInfo(src.Width,  src.Height, src.ColorType, src.AlphaType);

        var dest = new SKBitmap(destInfo);
        using var canvas = new SKCanvas(dest);
        canvas.Clear(SKColors.Transparent);
        canvas.Translate(dest.Width / 2f, dest.Height / 2f);

        switch (origin)
        {
            case SKEncodedOrigin.TopRight:    canvas.Scale(-1,  1);  break;                             // flip H
            case SKEncodedOrigin.BottomRight: canvas.RotateDegrees(180); break;                         // 180°
            case SKEncodedOrigin.BottomLeft:  canvas.Scale( 1, -1);  break;                             // flip V
            case SKEncodedOrigin.LeftTop:     canvas.Scale(-1,  1); canvas.RotateDegrees(-90); break;   // transpose
            case SKEncodedOrigin.RightTop:    canvas.RotateDegrees(90);  break;                         // 90° CW
            case SKEncodedOrigin.RightBottom: canvas.Scale(-1,  1); canvas.RotateDegrees(90);  break;   // transverse
            case SKEncodedOrigin.LeftBottom:  canvas.RotateDegrees(-90); break;                         // 90° CCW
        }

        canvas.Translate(-src.Width / 2f, -src.Height / 2f);
        canvas.DrawBitmap(src, 0, 0, SKSamplingOptions.Default);
        return dest;
    }
}
