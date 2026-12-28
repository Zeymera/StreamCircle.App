namespace StreamCircle.App.WebApi.Services.Abstractions;

internal interface IVideoThumbnailService
{
    /// <summary>
    /// Extracts one frame from the video at <paramref name="sourceUrl"/> (a presigned HTTP URL) and
    /// returns it as a JPEG, or null if ffmpeg is unavailable or the frame could not be produced.
    /// </summary>
    Task<MemoryStream?> GenerateAsync(Uri sourceUrl, CancellationToken ct);
}
