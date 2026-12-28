using Amazon;
using Amazon.S3;
using Amazon.S3.Model;
using Microsoft.Extensions.Options;
using StreamCircle.App.WebApi.Services.Abstractions;

namespace StreamCircle.App.WebApi.Services;

internal sealed class R2FileStorageService : IFileStorageService, IDisposable
{
    private readonly AmazonS3Client _s3;
    private readonly R2Options      _opts;
    private readonly ILogger<R2FileStorageService> _logger;

    private readonly TimeProvider _time;

    public R2FileStorageService(
        IOptions<R2Options> options,
        TimeProvider time,
        ILogger<R2FileStorageService> logger)
    {
        _opts    = options.Value;
        _time    = time;
        _logger  = logger;
        
        var config = new AmazonS3Config
        {
            ServiceURL    = _opts.Endpoint,
            ForcePathStyle = true,
        };        
        _s3 = new AmazonS3Client(_opts.AccessKeyId, _opts.SecretKey, config);
    }

    // ── Key conventions ───────────────────────────────────────────────────────
    private static string FileKey(Guid eventId, Guid fileId, string ext)  => $"{eventId}/{fileId}{ext}";
    private static string ThumbKey(Guid eventId, Guid fileId)              => $"{eventId}/{fileId}_thumb.jpg";

    // ── Folder init (called once when event is created) ───────────────────────
    public async Task InitFolderAsync(Guid eventId, CancellationToken ct = default)
    {
        var request = new PutObjectRequest
        {
            BucketName  = _opts.BucketName,
            Key         = $"{eventId}/.keep",
            ServerSideEncryptionMethod  = ServerSideEncryptionMethod.AES256,
            DisableDefaultChecksumValidation = true,
            DisablePayloadSigning = true
        };
        var response = await _s3.PutObjectAsync(request, ct);
        _logger.LogInformation("R2 folder initialised for event {EventId}. StatusCode={Status}.", eventId, response.HttpStatusCode);
    }

    // ── Folder object count ───────────────────────────────────────────────────
    public async Task<int> GetObjectCountAsync(Guid eventId, CancellationToken ct = default)
    {
        var listRequest = new ListObjectsV2Request
        {
            BucketName = _opts.BucketName,
            Prefix     = $"{eventId}/",
            MaxKeys    = 2,  // We only need to know whether count > 1, no need to scan all pages
        };
        var response = await _s3.ListObjectsV2Async(listRequest, ct);
        return response.S3Objects.Count;
    }

    // ── Folder delete ─────────────────────────────────────────────────────────
    public async Task DeleteFolderAsync(Guid eventId, CancellationToken ct = default)
    {
        var prefix = $"{eventId}/";
        string? continuationToken = null;

        var listRequest = new ListObjectsV2Request
        {
            BucketName         = _opts.BucketName,
            Prefix             = prefix,
            ContinuationToken  = continuationToken,
        };

        var listResponse = await _s3.ListObjectsV2Async(listRequest, ct);

        var deleteRequest = new DeleteObjectsRequest
        {
            BucketName = _opts.BucketName,
            Objects    = [.. listResponse.S3Objects.Select(o => new KeyVersion { Key = o.Key })],
        };
        await _s3.DeleteObjectsAsync(deleteRequest, ct);
        _logger.LogInformation("R2 folder deleted for event {EventId}. Objects removed: {Count}.",
            eventId, listResponse.S3Objects.Count);
    }

    // ── Server-side upload (for small files like cover photos) ───────────────
    public async Task SaveAsync(Guid eventId, Guid fileId, string extension, Stream content, CancellationToken ct)
    {
        var key = FileKey(eventId, fileId, extension);
        var request = new PutObjectRequest
        {
            BucketName                       = _opts.BucketName,
            Key                              = key,
            InputStream                      = content,
            DisableDefaultChecksumValidation = true,
            DisablePayloadSigning            = true,
        };
        await _s3.PutObjectAsync(request, ct);
        _logger.LogInformation("File saved to R2: {Key}.", key);
    }

    // ── CDN public URL (zero server bandwidth for downloads) ─────────────────
    public string? GetPublicDownloadUrl(Guid eventId, Guid fileId, string extension)
    {
        if (string.IsNullOrEmpty(_opts.CdnPublicUrl))
            return null;

        var key = FileKey(eventId, fileId, extension);
        return $"{_opts.CdnPublicUrl.TrimEnd('/')}/{key}";
    }

    // ── Presigned URL (generated server-side, used by browser directly) ───────
    public string GeneratePresignedUploadUrl(Guid eventId, Guid fileId, string extension, string contentType)
    {
        var request = new GetPreSignedUrlRequest
        {
            BucketName  = _opts.BucketName,
            Key         = FileKey(eventId, fileId, extension),
            Verb        = HttpVerb.PUT,
            ContentType = contentType,
            Expires     = _time.GetUtcNow().UtcDateTime.AddMinutes(15),
        };
        var url = _s3.GetPreSignedURL(request);
        _logger.LogDebug("Generated presigned URL for {EventId}/{FileId}{Ext}.", eventId, fileId, extension);
        return url;
    }

    public string GeneratePresignedDownloadUrl(
        Guid eventId, Guid fileId, string extension, TimeSpan lifetime, string? attachmentFileName = null)
    {
        var request = new GetPreSignedUrlRequest
        {
            BucketName = _opts.BucketName,
            Key        = FileKey(eventId, fileId, extension),
            Verb       = HttpVerb.GET,
            Expires    = _time.GetUtcNow().UtcDateTime.Add(lifetime),
        };
        if (!string.IsNullOrEmpty(attachmentFileName))
        {
            // ASCII fallback name plus an RFC 5987 UTF-8 name so non-Latin file names survive.
            var ascii = new string(attachmentFileName
                .Select(c => c is < ' ' or > '~' or '"' or '\\' ? '_' : c).ToArray());
            request.ResponseHeaderOverrides.ContentDisposition =
                $"attachment; filename=\"{ascii}\"; filename*=UTF-8''{Uri.EscapeDataString(attachmentFileName)}";
        }
        return _s3.GetPreSignedURL(request);
    }

    // ── Thumbnail (server uploads after client confirms) ──────────────────────
    public async Task SaveThumbnailAsync(Guid eventId, Guid fileId, Stream thumbnail, CancellationToken ct)
    {
        var key = ThumbKey(eventId, fileId);
        var request = new PutObjectRequest
        {
            BucketName                       = _opts.BucketName,
            Key                              = key,
            InputStream                      = thumbnail,
            ContentType                      = "image/jpeg",
            DisableDefaultChecksumValidation = true,
            DisablePayloadSigning            = true,
        };
        await _s3.PutObjectAsync(request, ct);
        _logger.LogInformation("Thumbnail saved to R2: {Key}.", key);
    }

    // ── Delete ────────────────────────────────────────────────────────────────
    public async Task DeleteAsync(Guid eventId, Guid fileId, string extension, CancellationToken ct = default)
    {
        var key = FileKey(eventId, fileId, extension);
        await _s3.DeleteObjectAsync(_opts.BucketName, key, ct);
        _logger.LogInformation("File deleted from R2: {Key}.", key);
    }

    public async Task DeleteThumbnailAsync(Guid eventId, Guid fileId, CancellationToken ct = default)
    {
        var key = ThumbKey(eventId, fileId);
        await _s3.DeleteObjectAsync(_opts.BucketName, key, ct);
        _logger.LogInformation("Thumbnail deleted from R2: {Key}.", key);
    }

    // ── Read (server proxies to client) ───────────────────────────────────────
    public async Task<Stream?> OpenReadAsync(Guid eventId, Guid fileId, string extension, CancellationToken ct)
    {
        try
        {
            var response = await _s3.GetObjectAsync(_opts.BucketName, FileKey(eventId, fileId, extension), ct);
            return response.ResponseStream;
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    public async Task<Stream?> OpenReadThumbnailAsync(Guid eventId, Guid fileId, CancellationToken ct)
    {
        try
        {
            var response = await _s3.GetObjectAsync(_opts.BucketName, ThumbKey(eventId, fileId), ct);
            return response.ResponseStream;
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    public void Dispose() => _s3.Dispose();
}
