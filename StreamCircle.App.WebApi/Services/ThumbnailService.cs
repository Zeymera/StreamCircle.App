using ImageMagick;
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

        if (!_supportedMime.Contains(mime))
            return null;

        try
        {
            var buffer = new MemoryStream();
            await source.CopyToAsync(buffer, ct);
            buffer.Position = 0;

            return await Task.Run(() =>
            {
                using var image = new MagickImage(buffer);

                image.AutoOrient();

                if (image.Width > MaxDimension || image.Height > MaxDimension)
                {
                    var size = new MagickGeometry(MaxDimension, MaxDimension)
                    {
                        IgnoreAspectRatio = false,
                    };
                    image.Resize(size);
                }

                image.Format = MagickFormat.Jpeg;
                image.Quality = 82;
                image.Strip();

                var output = new MemoryStream();
                image.Write(output);
                output.Position = 0;
                return output;
            }, ct);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Thumbnail generation failed for MIME {Mime}.", mime);
            return null;
        }
    }
}
