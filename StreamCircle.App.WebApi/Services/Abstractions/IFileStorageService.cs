namespace StreamCircle.App.WebApi.Services.Abstractions;

internal interface IFileStorageService
{
    /// <summary>Returns a presigned PUT URL the browser can use to upload directly to R2.</summary>
    string GeneratePresignedUploadUrl(Guid eventId, Guid fileId, string extension, string contentType);

    /// <summary>
    /// Returns a public CDN URL for downloading a file if a CDN is configured, otherwise null.
    /// When null the caller must proxy the file through the server.
    /// </summary>
    string? GetPublicDownloadUrl(Guid eventId, Guid fileId, string extension);

    /// <summary>
    /// Returns a short-lived presigned GET URL for the original file. Used by ffmpeg to read just the
    /// bytes it needs (HTTP range requests) instead of downloading a multi-hundred-MB video.
    /// </summary>
    /// <remarks>
    /// When <paramref name="attachmentFileName"/> is set, the URL forces <c>Content-Disposition: attachment</c>
    /// so the browser saves the file instead of playing it. The bytes come straight from R2.
    /// </remarks>
    string GeneratePresignedDownloadUrl(
        Guid eventId, Guid fileId, string extension, TimeSpan lifetime, string? attachmentFileName = null);

    /// <summary>Server-side upload for small files (e.g. cover photos).</summary>
    Task SaveAsync(Guid eventId, Guid fileId, string extension, Stream content, CancellationToken ct);

    /// <summary>Creates the {eventId}/ folder in R2 by uploading a zero-byte placeholder.</summary>
    Task InitFolderAsync(Guid eventId, CancellationToken ct = default);

    /// <summary>Returns the number of objects under the {eventId}/ prefix.</summary>
    Task<int> GetObjectCountAsync(Guid eventId, CancellationToken ct = default);

    /// <summary>Deletes all R2 objects under the {eventId}/ prefix (files, thumbnails, placeholder).</summary>
    Task DeleteFolderAsync(Guid eventId, CancellationToken ct = default);

    /// <summary>Server-side upload (used for thumbnails only).</summary>
    Task SaveThumbnailAsync(Guid eventId, Guid fileId, Stream thumbnail, CancellationToken ct);

    Task DeleteAsync(Guid eventId, Guid fileId, string extension, CancellationToken ct = default);
    Task DeleteThumbnailAsync(Guid eventId, Guid fileId, CancellationToken ct = default);

    /// <summary>Download a file from R2 (used for thumbnail generation after confirm).</summary>
    Task<Stream?> OpenReadAsync(Guid eventId, Guid fileId, string extension, CancellationToken ct);
    Task<Stream?> OpenReadThumbnailAsync(Guid eventId, Guid fileId, CancellationToken ct);
}
