namespace StreamCircle.App.WebApi.Services.Abstractions;

internal interface IThumbnailService
{
    /// <summary>Returns a JPEG thumbnail stream, or null for unsupported types (e.g. video).</summary>
    Task<MemoryStream?> GenerateAsync(Stream source, string mimeType, CancellationToken ct);
}
