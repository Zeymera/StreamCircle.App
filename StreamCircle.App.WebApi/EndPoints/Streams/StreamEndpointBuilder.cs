using System.IO;
using System.IO.Compression;
using Microsoft.EntityFrameworkCore;
using StreamCircle.App.Contracts.Files;
using StreamCircle.App.Domain.Enums;
using StreamCircle.App.Domain.Events;
using StreamCircle.App.Infrastructure;
using StreamCircle.App.WebApi.Filters;
using StreamCircle.App.WebApi.Services.Abstractions;

namespace StreamCircle.App.WebApi.EndPoints.Auths;

internal static class StreamEndpointBuilder
{
    private const long MaxImageBytes = 50L  * 1024 * 1024;
    private const long MaxVideoBytes = 500L * 1024 * 1024;

    private static readonly Dictionary<string, (string ext, StreamType st, ImageType it)> _mimeMap
        = new(StringComparer.OrdinalIgnoreCase)
    {
        // ── Images ───────────────────────────────────────────────────────────
        ["image/jpeg"]       = (".jpg",  StreamType.Image, ImageType.Jpeg),
        ["image/jpg"]        = (".jpg",  StreamType.Image, ImageType.Jpeg),
        ["image/png"]        = (".png",  StreamType.Image, ImageType.Png),
        ["image/gif"]        = (".gif",  StreamType.Image, ImageType.Gif),
        ["image/webp"]       = (".webp", StreamType.Image, ImageType.Webp),
        ["image/heic"]       = (".heic", StreamType.Image, ImageType.None),
        ["image/heif"]       = (".heif", StreamType.Image, ImageType.None),
        // ── Videos ──────────────────────────────────────────────────────────
        ["video/mp4"]        = (".mp4",  StreamType.Video, ImageType.None),
        ["video/quicktime"]  = (".mov",  StreamType.Video, ImageType.None),
        ["video/mpeg"]       = (".mpeg", StreamType.Video, ImageType.None),
        ["video/x-msvideo"]  = (".avi",  StreamType.Video, ImageType.None),
        ["video/x-matroska"] = (".mkv",  StreamType.Video, ImageType.None),
        // ── Mobile-specific MIME types ────────────────────────────────────────
        ["video/3gpp"]       = (".3gp",  StreamType.Video, ImageType.None),  // Android
        ["video/3gpp2"]      = (".3g2",  StreamType.Video, ImageType.None),  // older Android
        ["video/x-m4v"]      = (".m4v",  StreamType.Video, ImageType.None),  // iOS
        ["video/mp4v-es"]    = (".mp4",  StreamType.Video, ImageType.None),  // Samsung
        ["video/x-ms-wmv"]   = (".wmv",  StreamType.Video, ImageType.None),  // Windows
    };

    // Extension-based fallback when mobile sends application/octet-stream or empty MIME.
    private static readonly Dictionary<string, (string ext, StreamType st, ImageType it)> _extMap
        = new(StringComparer.OrdinalIgnoreCase)
    {
        [".jpg"]  = (".jpg",  StreamType.Image, ImageType.Jpeg),
        [".jpeg"] = (".jpg",  StreamType.Image, ImageType.Jpeg),
        [".png"]  = (".png",  StreamType.Image, ImageType.Png),
        [".gif"]  = (".gif",  StreamType.Image, ImageType.Gif),
        [".webp"] = (".webp", StreamType.Image, ImageType.Webp),
        [".heic"] = (".heic", StreamType.Image, ImageType.None),
        [".heif"] = (".heif", StreamType.Image, ImageType.None),
        [".mp4"]  = (".mp4",  StreamType.Video, ImageType.None),
        [".mov"]  = (".mov",  StreamType.Video, ImageType.None),
        [".m4v"]  = (".m4v",  StreamType.Video, ImageType.None),
        [".3gp"]  = (".3gp",  StreamType.Video, ImageType.None),
        [".3g2"]  = (".3g2",  StreamType.Video, ImageType.None),
        [".mpeg"] = (".mpeg", StreamType.Video, ImageType.None),
        [".avi"]  = (".avi",  StreamType.Video, ImageType.None),
        [".mkv"]  = (".mkv",  StreamType.Video, ImageType.None),
    };

    private static bool TryResolveMeta(string mime, string fileName,
        out (string ext, StreamType st, ImageType it) meta)
    {
        if (_mimeMap.TryGetValue(mime, out meta)) return true;
        var fileExt = Path.GetExtension(fileName);
        if (!string.IsNullOrEmpty(fileExt) && _extMap.TryGetValue(fileExt, out meta)) return true;
        meta = default;
        return false;
    }

    public static IEndpointRouteBuilder MapStreamEndPoints(this IEndpointRouteBuilder app)
    {
        var files = app.MapGroup("/api/events/{eventId:guid}/files").RequireAuthorization().AddEndpointFilter<ResolvedUserFilter>();

        // Server-side upload (file streams through server → R2)
        files.MapPost("/upload", Upload)
            .WithName("UploadFile")
            .DisableAntiforgery()
            .Produces<FileItem>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);

        // Step 1: browser asks server for a presigned upload URL
        files.MapPost("/presign", Presign)
            .WithName("PresignUpload")
            .Produces<PresignResponse>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);

        // Step 2: browser uploads directly to R2, then calls confirm
        files.MapPost("/{fileId:guid}/confirm", Confirm)
            .WithName("ConfirmUpload")
            .Produces<FileItem>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);

        files.MapGet("/", GetFiles)
            .WithName("GetFiles")
            .Produces<FilePageResponse>();

        files.MapGet("/download.zip", DownloadZip)
            .WithName("DownloadEventZip")
            .Produces(StatusCodes.Status200OK, contentType: "application/zip")
            .ProducesProblem(StatusCodes.Status404NotFound);

        files.MapDelete("/", BulkDelete)
            .WithName("BulkDeleteFiles")
            .Produces(StatusCodes.Status204NoContent);

        // Anonymous live feed — shows latest images on the guest upload page
        app.MapGet("/api/events/{eventId:guid}/live-feed", LiveFeed)
            .WithName("LiveFeed")
            .AllowAnonymous()
            .Produces<IReadOnlyList<FeedItem>>();

        // File serving — proxied through server (R2 bucket is private)
        app.MapGet("/api/files/{fileId:guid}", ServeFile)
            .WithName("ServeFile")
            .AllowAnonymous();

        app.MapGet("/api/files/{fileId:guid}/thumbnail", ServeThumbnail)
            .WithName("ServeThumbnail")
            .AllowAnonymous();

        // Anonymous guest upload (legacy multipart) — kept for older clients during rollout
        app.MapPost("/api/events/{eventId:guid}/guest-upload", GuestUpload)
            .WithName("GuestUploadFile")
            .DisableAntiforgery()
            .AllowAnonymous()
            .Produces<FileItem>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);

        // Anonymous presigned-URL flow: browser uploads directly to R2 (no server bandwidth).
        // Same validation as GuestUpload (event status, file limit, mime/size guards).
        app.MapPost("/api/events/{eventId:guid}/guest-presign", GuestPresign)
            .WithName("GuestPresign")
            .AllowAnonymous()
            .Produces<PresignResponse>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);

        app.MapPost("/api/events/{eventId:guid}/guest-confirm/{fileId:guid}", GuestConfirm)
            .WithName("GuestConfirm")
            .AllowAnonymous()
            .Produces<FileItem>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return app;
    }

    // ── POST /api/events/{eventId}/files/upload ───────────────────────────────
    private static async Task<IResult> Upload(
        Guid eventId,
        HttpContext ctx,
        AppDbContext db,
        ICurrentUserService currentUser,
        IFileStorageService storage,
        IThumbnailService thumbs,
        IServiceScopeFactory scopeFactory,
        TimeProvider time,
        ILoggerFactory loggerFactory,
        CancellationToken ct)
    {
        var logger = loggerFactory.CreateLogger("Streams");
        var auth   = await currentUser.ResolveAsync(ct);

        logger.LogInformation("Upload: request received for event {EventId} by user {UserId}.",
            eventId, auth.Id);

        var belongs = await db.EventSet.AnyAsync(
            e => e.Id == eventId && e.UserId == auth.Id!.Value, ct);
        if (!belongs)
        {
            logger.LogWarning("Upload: event {EventId} not found or not owned by user {UserId}.",
                eventId, auth.Id);
            return TypedResults.NotFound();
        }

        if (!ctx.Request.HasFormContentType)
        {
            logger.LogWarning("Upload: non-multipart request rejected for event {EventId}. ContentType={ContentType}.",
                eventId, ctx.Request.ContentType);
            return TypedResults.BadRequest("Multipart expected.");
        }

        var form = await ctx.Request.ReadFormAsync(ct);
        var part = form.Files.GetFile("file");
        if (part is null)
        {
            logger.LogWarning("Upload: no 'file' part in form for event {EventId}. Form fields: {Fields}.",
                eventId, string.Join(",", form.Files.Select(f => f.Name)));
            return TypedResults.BadRequest("No file.");
        }

        var mime     = part.ContentType.Split(';')[0].Trim().ToLowerInvariant();
        var fileName = string.IsNullOrWhiteSpace(part.FileName) ? "" : part.FileName;

        logger.LogInformation("Upload: received file '{FileName}' ({Mime}, reported size={Size} bytes) for event {EventId}.",
            fileName, mime, part.Length, eventId);

        if (!TryResolveMeta(mime, fileName, out var meta))
        {
            logger.LogWarning("Upload: unsupported file type '{Mime}' for file '{FileName}' event {EventId}.",
                mime, fileName, eventId);
            return TypedResults.BadRequest($"Unsupported file type '{mime}'. Supported: JPEG, PNG, GIF, WEBP, HEIC, MP4, MOV, 3GP.");
        }

        var maxBytes = meta.st == StreamType.Video ? MaxVideoBytes : MaxImageBytes;
        if (part.Length > 0 && part.Length > maxBytes)
        {
            logger.LogWarning("Upload: file '{FileName}' too large ({Size} bytes > {Max} bytes) for event {EventId}.",
                fileName, part.Length, maxBytes, eventId);
            return TypedResults.BadRequest("File too large.");
        }

        var fileId = Guid.CreateVersion7();
        var (ext, streamType, imageType) = meta;

        await using var srcStream = part.OpenReadStream();
        var data = new MemoryStream();
        await srcStream.CopyToAsync(data, ct);
        var bytes = data.ToArray();

        if (bytes.LongLength > maxBytes)
        {
            logger.LogWarning("Upload: file '{FileName}' too large after read ({Size} bytes > {Max} bytes) for event {EventId}.",
                fileName, bytes.LongLength, maxBytes, eventId);
            return TypedResults.BadRequest("File too large.");
        }

        await storage.SaveAsync(eventId, fileId, ext, new MemoryStream(bytes), ct);

        var entryName = string.IsNullOrWhiteSpace(part.FileName) ? $"{fileId}{ext}" : part.FileName;
        var item = StreamCircleItem.CreateWithId(
            id: fileId, eventId: eventId, name: entryName,
            storedExtension: ext, container: eventId.ToString(),
            fileSizeBytes: bytes.LongLength, time: time, streamType: streamType,
            imageType: imageType, imageSubType: ImageSubType.Other);

        db.StreamCircleItemSet.Add(item);
        var uploadStats = await db.UserStatsSet.FirstOrDefaultAsync(s => s.UserId == auth.Id!.Value, ct);
        uploadStats?.OnFileUploaded(time.GetUtcNow());
        await db.SaveChangesAsync(ct);

        if (streamType == StreamType.Image)
            _ = GenerateThumbnailAsync(scopeFactory, eventId, fileId, ext, mime, logger);

        logger.LogInformation("Upload: SUCCESS '{Name}' ({Mime}, {Size} bytes, fileId={FileId}) for event {EventId}.",
            entryName, mime, bytes.LongLength, fileId, eventId);
        return TypedResults.Created($"/api/files/{fileId}", ToFileItem(item));
    }

    // ── POST /api/events/{eventId}/files/presign ──────────────────────────────
    private static async Task<IResult> Presign(
        Guid eventId,
        PresignRequest request,
        AppDbContext db,
        ICurrentUserService currentUser,
        IFileStorageService storage,
        ILoggerFactory loggerFactory,
        CancellationToken ct)
    {
        var logger = loggerFactory.CreateLogger("Streams");
        var auth   = await currentUser.ResolveAsync(ct);
        var ev     = await db.EventSet.AnyAsync(
            e => e.Id == eventId && e.UserId == auth.Id!.Value, ct);
        if (!ev) return TypedResults.NotFound();

        var mime = request.ContentType.Split(';')[0].Trim().ToLowerInvariant();
        if (!TryResolveMeta(mime, request.FileName, out var meta))
            return TypedResults.BadRequest($"Unsupported file type '{mime}'. Supported: JPEG, PNG, GIF, WEBP, HEIC, MP4, MOV, 3GP.");

        var maxBytes = meta.st == StreamType.Video ? MaxVideoBytes : MaxImageBytes;
        if (request.FileSizeBytes > maxBytes)
            return TypedResults.BadRequest("File exceeds maximum allowed size.");

        var fileId = Guid.CreateVersion7();
        var (ext, _, _) = meta;

        // For HEIC/HEIF: browser uploads original, server converts to JPEG during confirm
        var uploadContentType = mime;
        var url = storage.GeneratePresignedUploadUrl(eventId, fileId, ext, uploadContentType);

        logger.LogInformation("Presigned URL issued for {FileName} ({Mime}) event {EventId}.",
            request.FileName, mime, eventId);

        return TypedResults.Ok(new PresignResponse(fileId, new Uri(url), ext));
    }

    // ── POST /api/events/{eventId}/files/{fileId}/confirm ─────────────────────
    private static async Task<IResult> Confirm(
        Guid eventId,
        Guid fileId,
        ConfirmUploadRequest request,
        AppDbContext db,
        ICurrentUserService currentUser,
        IFileStorageService storage,
        IThumbnailService thumbs,
        IServiceScopeFactory scopeFactory,
        TimeProvider time,
        ILoggerFactory loggerFactory,
        CancellationToken ct)
    {
        var logger  = loggerFactory.CreateLogger("Streams");
        var auth    = await currentUser.ResolveAsync(ct);
        var belongs = await db.EventSet.AnyAsync(
            e => e.Id == eventId && e.UserId == auth.Id!.Value, ct);
        if (!belongs) return TypedResults.NotFound();

        var mime = request.ContentType.Split(';')[0].Trim().ToLowerInvariant();
        if (!TryResolveMeta(mime, request.FileName, out var meta))
            return TypedResults.BadRequest($"Unsupported file type '{mime}'. Supported: JPEG, PNG, GIF, WEBP, HEIC, MP4, MOV, 3GP.");

        var subType = request.SubType?.ToLowerInvariant() switch
        {
            "banner" => ImageSubType.Banner,
            _        => ImageSubType.Other,
        };

        var itemWithId = StreamCircleItem.CreateWithId(
            id:              fileId,
            eventId:         eventId,
            name:            request.FileName,
            storedExtension: request.StoredExtension,
            container:       eventId.ToString(),
            fileSizeBytes:   request.FileSizeBytes,
            time:            time,
            streamType:      meta.st,
            imageType:       meta.it,
            imageSubType:    subType);

        db.StreamCircleItemSet.Add(itemWithId);
        var confirmStats = await db.UserStatsSet.FirstOrDefaultAsync(s => s.UserId == auth.Id!.Value, ct);
        confirmStats?.OnFileUploaded(time.GetUtcNow());
        await db.SaveChangesAsync(ct);

        logger.LogInformation("Upload confirmed: {FileId} for event {EventId}.", fileId, eventId);

        // Fire-and-forget thumbnail generation — does not block the response
        if (meta.st == StreamType.Image)
        {
            _ = GenerateThumbnailAsync(scopeFactory, eventId, fileId, request.StoredExtension, mime, logger);
        }

        return TypedResults.Created($"/api/files/{fileId}", ToFileItem(itemWithId));
    }

    // ── GET /api/events/{eventId}/files ───────────────────────────────────────
    private static async Task<IResult> GetFiles(
        Guid eventId,
        int page,
        int size,
        AppDbContext db,
        ICurrentUserService currentUser,
        CancellationToken ct)
    {
        var auth    = await currentUser.ResolveAsync(ct);
        var belongs = await db.EventSet.AnyAsync(
            e => e.Id == eventId && e.UserId == auth.Id!.Value, ct);
        if (!belongs) return TypedResults.NotFound();

        if (page < 1) page = 1;
        if (size < 1 || size > 100) size = 20;

        var total = await db.StreamCircleItemSet.CountAsync(s => s.EventId == eventId, ct);
        var items = await db.StreamCircleItemSet
            .AsNoTracking()
            .Where(s => s.EventId == eventId)
            .OrderByDescending(s => s.CreatedAt)
            .Skip((page - 1) * size)
            .Take(size)
            .ToListAsync(ct);

        return TypedResults.Ok(new FilePageResponse(items.Select(ToFileItem).ToList(), total, page, size));
    }

    // ── DELETE /api/events/{eventId}/files ────────────────────────────────────
    private static async Task<IResult> BulkDelete(
        Guid eventId,
        [Microsoft.AspNetCore.Mvc.FromBody] List<Guid> fileIds,
        AppDbContext db,
        ICurrentUserService currentUser,
        IFileStorageService storage,
        ILoggerFactory loggerFactory,
        CancellationToken ct)
    {
        var logger  = loggerFactory.CreateLogger("Streams");
        var auth    = await currentUser.ResolveAsync(ct);
        var belongs = await db.EventSet.AnyAsync(
            e => e.Id == eventId && e.UserId == auth.Id!.Value, ct);
        if (!belongs) return TypedResults.NotFound();

        var items = await db.StreamCircleItemSet
            .Where(s => s.EventId == eventId && fileIds.Contains(s.Id))
            .ToListAsync(ct);

        foreach (var item in items)
        {
            await storage.DeleteAsync(eventId, item.Id, item.StoredExtension, ct);
            await storage.DeleteThumbnailAsync(eventId, item.Id, ct);
            db.StreamCircleItemSet.Remove(item);
        }

        await db.SaveChangesAsync(ct);
        logger.LogInformation("Deleted {Count} files from event {EventId}.", items.Count, eventId);
        return TypedResults.NoContent();
    }

    // ── GET /api/files/{fileId} ───────────────────────────────────────────────
    private static async Task<IResult> ServeFile(
        Guid fileId,
        HttpContext httpCtx,
        AppDbContext db,
        IFileStorageService storage,
        TimeProvider time,
        CancellationToken ct)
    {
        var item = await db.StreamCircleItemSet
            .Include(s => s.Event)
            .FirstOrDefaultAsync(s => s.Id == fileId, ct);
        if (item is null) return TypedResults.NotFound();

        // Authenticated event owners can always access their own files.
        // Anonymous requests are allowed only while the event is open for uploads
        // OR while an active gallery share exists for the event.
        var isAuth = httpCtx.User.Identity?.IsAuthenticated == true;
        if (!isAuth && !await IsAnonymousAccessPermitted(item.EventId, item.Event.Status, db, time, ct))
            return TypedResults.NotFound();

        item.IncrementDownloadCount();
        await db.SaveChangesAsync(CancellationToken.None);

        var cdnUrl = storage.GetPublicDownloadUrl(item.EventId, fileId, item.StoredExtension);
        if (cdnUrl is not null)
            return TypedResults.Redirect(cdnUrl, permanent: false);

        var stream = await storage.OpenReadAsync(item.EventId, fileId, item.StoredExtension, ct);
        if (stream is null) return TypedResults.NotFound();

        var mime = MimeFromExtension(item.StoredExtension);
        return TypedResults.Stream(stream, mime, item.Name, enableRangeProcessing: true);
    }

    // ── GET /api/files/{fileId}/thumbnail ─────────────────────────────────────
    private static async Task<IResult> ServeThumbnail(
        Guid fileId,
        HttpContext httpCtx,
        AppDbContext db,
        IFileStorageService storage,
        TimeProvider time,
        CancellationToken ct)
    {
        var item = await db.StreamCircleItemSet.AsNoTracking()
            .Include(s => s.Event)
            .FirstOrDefaultAsync(s => s.Id == fileId, ct);
        if (item is null) return TypedResults.NotFound();

        var isAuth = httpCtx.User.Identity?.IsAuthenticated == true;
        if (!isAuth && !await IsAnonymousAccessPermitted(item.EventId, item.Event.Status, db, time, ct))
            return TypedResults.NotFound();

        var stream = await storage.OpenReadThumbnailAsync(item.EventId, fileId, ct)
                  ?? await storage.OpenReadAsync(item.EventId, fileId, item.StoredExtension, ct);
        if (stream is null) return TypedResults.NotFound();

        return TypedResults.Stream(stream, "image/jpeg", enableRangeProcessing: false);
    }

    /// <summary>
    /// Anonymous file access is allowed when:
    ///   1. The event is still open for uploads (guests at the event), OR
    ///   2. An active, non-expired gallery share exists (gallery share viewers).
    /// Any other state requires authentication.
    /// </summary>
    private static async Task<bool> IsAnonymousAccessPermitted(
        Guid eventId, EventStatus status, AppDbContext db, TimeProvider time, CancellationToken ct)
    {
        if (status is EventStatus.Waiting or EventStatus.Active)
            return true;

        var now = time.GetUtcNow().UtcDateTime;
        return await db.EventShareSet
            .AnyAsync(s => s.EventId == eventId && s.IsActive && s.ExpiresAt > now, ct);
    }

    // ── Background thumbnail generation ──────────────────────────────────────
    // Hamming distance below this threshold => same image (post-recompression / minor edit).
    // 5 is the commonly-cited sweet spot for pHash-based duplicate detection.
    private const int DuplicateHammingThreshold = 5;

    // Loads non-null pHashes for the event and returns the earliest one within the
    // Hamming distance threshold. Per-event volumes are small (<1000s) so an in-memory
    // scan after the (EventId, Phash) index lookup is fine for MVP scale.
    private static async Task<Guid?> FindDuplicateAsync(AppDbContext db, Guid eventId, Guid currentFileId, long phash)
    {
        var candidates = await db.StreamCircleItemSet
            .AsNoTracking()
            .Where(s => s.EventId == eventId
                     && s.Id != currentFileId
                     && s.Phash != null
                     && s.DuplicateOfFileId == null)
            .OrderBy(s => s.CreatedAt)
            .Select(s => new { s.Id, Phash = s.Phash!.Value })
            .ToListAsync(CancellationToken.None);

        foreach (var c in candidates)
        {
            if (IPerceptualHashService.HammingDistance(c.Phash, phash) <= DuplicateHammingThreshold)
                return c.Id;
        }
        return null;
    }

    private static async Task GenerateThumbnailAsync(
        IServiceScopeFactory scopeFactory,
        Guid eventId, Guid fileId, string extension, string mime,
        ILogger logger)
    {
        try
        {
            await using var scope   = scopeFactory.CreateAsyncScope();
            var storage = scope.ServiceProvider.GetRequiredService<IFileStorageService>();
            var thumbs  = scope.ServiceProvider.GetRequiredService<IThumbnailService>();
            var phasher = scope.ServiceProvider.GetRequiredService<IPerceptualHashService>();
            var db      = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            logger.LogInformation("[ThumbnailPipeline] Starting for fileId={FileId} ext={Ext} mime={Mime} event={EventId}.",
                fileId, extension, mime, eventId);

            var original = await storage.OpenReadAsync(eventId, fileId, extension, CancellationToken.None);
            if (original is null)
            {
                logger.LogWarning("[ThumbnailPipeline] R2 file not found for fileId={FileId} ext={Ext}.", fileId, extension);
                return;
            }

            var buffer = new MemoryStream();
            await using (original)
                await original.CopyToAsync(buffer, CancellationToken.None);

            logger.LogInformation("[ThumbnailPipeline] Downloaded {Bytes} bytes from R2 for fileId={FileId}.", buffer.Length, fileId);

            buffer.Position = 0;
            var thumbnail = await thumbs.GenerateAsync(buffer, mime, CancellationToken.None);
            if (thumbnail is not null)
            {
                await using (thumbnail)
                    await storage.SaveThumbnailAsync(eventId, fileId, thumbnail, CancellationToken.None);
                logger.LogInformation("[ThumbnailPipeline] Thumbnail saved to R2 for fileId={FileId}.", fileId);
            }
            else
            {
                logger.LogWarning("[ThumbnailPipeline] Thumbnail generation returned null for fileId={FileId} mime={Mime}. " +
                    "File will have no thumbnail.", fileId, mime);
            }

            buffer.Position = 0;
            var phash = phasher.Compute(buffer);
            if (phash is not null)
            {
                // Write pHash first so concurrent thumbnail jobs can find this file
                // when they run FindDuplicateAsync. Previously, searching before writing
                // caused both uploads to see Phash=null for each other → race condition
                // where neither got marked as duplicate.
                await db.StreamCircleItemSet
                    .Where(s => s.Id == fileId)
                    .ExecuteUpdateAsync(s => s
                        .SetProperty(x => x.Phash, phash), CancellationToken.None);

                Guid? duplicateOf = await FindDuplicateAsync(db, eventId, fileId, phash.Value);
                if (duplicateOf is not null)
                {
                    await db.StreamCircleItemSet
                        .Where(s => s.Id == fileId)
                        .ExecuteUpdateAsync(s => s
                            .SetProperty(x => x.DuplicateOfFileId, duplicateOf), CancellationToken.None);
                    logger.LogInformation("Duplicate detected: {FileId} ≈ {DuplicateOf} (event {EventId}).",
                        fileId, duplicateOf, eventId);
                }
            }

            logger.LogInformation("[ThumbnailPipeline] Completed for fileId={FileId}.", fileId);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Thumbnail generation failed for {FileId}.", fileId);
        }
    }

    // ── POST /api/events/{eventId}/guest-upload (anonymous) ──────────────────
    private static async Task<IResult> GuestUpload(
        Guid eventId,
        HttpContext ctx,
        AppDbContext db,
        IFileStorageService storage,
        IThumbnailService thumbs,
        IServiceScopeFactory scopeFactory,
        TimeProvider time,
        ILoggerFactory loggerFactory,
        CancellationToken ct)
    {
        var logger = loggerFactory.CreateLogger("Streams");

        logger.LogInformation("GuestUpload: request received for event {EventId} from IP {Ip}.",
            eventId, ctx.Connection.RemoteIpAddress);

        var ev = await db.EventSet
            .FirstOrDefaultAsync(e => e.Id == eventId, ct);
        if (ev is null)
        {
            logger.LogWarning("GuestUpload: event {EventId} not found.", eventId);
            return TypedResults.NotFound();
        }
        if (ev.Status is EventStatus.Archived or EventStatus.Cancelled or EventStatus.Completed)
        {
            logger.LogWarning("GuestUpload: event {EventId} rejected — status is {Status}.", eventId, ev.Status);
            return TypedResults.BadRequest("This event is no longer accepting uploads.");
        }

        // Enforce file limit set by the event's plan (0 = unlimited)
        if (ev.FileLimit > 0)
        {
            var currentCount = await db.StreamCircleItemSet.CountAsync(s => s.EventId == eventId, ct);
            if (currentCount >= ev.FileLimit)
            {
                logger.LogWarning("GuestUpload: event {EventId} has reached its file limit ({Limit}).", eventId, ev.FileLimit);
                return TypedResults.BadRequest($"This event has reached its upload limit of {ev.FileLimit} files.");
            }
        }

        if (!ctx.Request.HasFormContentType)
        {
            logger.LogWarning("GuestUpload: non-multipart request rejected for event {EventId}. ContentType={ContentType}.",
                eventId, ctx.Request.ContentType);
            return TypedResults.BadRequest("Multipart expected.");
        }

        var form = await ctx.Request.ReadFormAsync(ct);
        var part = form.Files.GetFile("file");
        if (part is null)
        {
            logger.LogWarning("GuestUpload: no 'file' part in form for event {EventId}. Form fields: {Fields}.",
                eventId, string.Join(",", form.Files.Select(f => f.Name)));
            return TypedResults.BadRequest("No file.");
        }

        var mime = part.ContentType.Split(';')[0].Trim().ToLowerInvariant();
        // Use filename as fallback when browser sends no/empty filename
        var fileName = string.IsNullOrWhiteSpace(part.FileName) ? "" : part.FileName;

        logger.LogInformation("GuestUpload: received file '{FileName}' ({Mime}, reported size={Size} bytes) for event {EventId}.",
            fileName, mime, part.Length, eventId);

        if (!TryResolveMeta(mime, fileName, out var meta))
        {
            logger.LogWarning("GuestUpload: unsupported file type '{Mime}' for file '{FileName}' event {EventId}.",
                mime, fileName, eventId);
            return TypedResults.BadRequest($"Unsupported file type '{mime}'. Supported: JPEG, PNG, GIF, WEBP, HEIC, MP4, MOV, 3GP.");
        }

        var maxBytes = meta.st == StreamType.Video ? MaxVideoBytes : MaxImageBytes;
        // part.Length is -1 on mobile when the browser omits Content-Length for the part.
        // Reject only when the reported size is known and over the limit.
        if (part.Length > 0 && part.Length > maxBytes)
        {
            logger.LogWarning("GuestUpload: file '{FileName}' too large ({Size} bytes > {Max} bytes) for event {EventId}.",
                fileName, part.Length, maxBytes, eventId);
            return TypedResults.BadRequest("File too large.");
        }

        var fileId = Guid.CreateVersion7();
        var (ext, streamType, imageType) = meta;

        await using var srcStream = part.OpenReadStream();
        var data = new MemoryStream();
        await srcStream.CopyToAsync(data, ct);
        var bytes = data.ToArray();

        // Check actual size now that we have the bytes
        if (bytes.LongLength > maxBytes)
        {
            logger.LogWarning("GuestUpload: file '{FileName}' too large after read ({Size} bytes > {Max} bytes) for event {EventId}.",
                fileName, bytes.LongLength, maxBytes, eventId);
            return TypedResults.BadRequest("File too large.");
        }

        await storage.SaveAsync(eventId, fileId, ext, new MemoryStream(bytes), ct);

        var entryName = string.IsNullOrWhiteSpace(part.FileName) ? $"{fileId}{ext}" : part.FileName;
        var item = StreamCircleItem.CreateWithId(
            id: fileId, eventId: eventId, name: entryName,
            storedExtension: ext, container: eventId.ToString(),
            fileSizeBytes: bytes.LongLength, time: time, streamType: streamType,
            imageType: imageType, imageSubType: ImageSubType.Other);

        if (ev.Status == EventStatus.Waiting)
            ev.Activate();

        db.StreamCircleItemSet.Add(item);
        var guestStats = await db.UserStatsSet.FirstOrDefaultAsync(s => s.UserId == ev.UserId, ct);
        guestStats?.OnFileUploaded(time.GetUtcNow());
        await db.SaveChangesAsync(CancellationToken.None);

        if (streamType == StreamType.Image)
            _ = GenerateThumbnailAsync(scopeFactory, eventId, fileId, ext, mime, logger);

        logger.LogInformation("GuestUpload: SUCCESS '{Name}' ({Mime}, {Size} bytes, fileId={FileId}) for event {EventId}.",
            entryName, mime, bytes.LongLength, fileId, eventId);
        return TypedResults.Created($"/api/files/{fileId}", ToFileItem(item));
    }

    // ── POST /api/events/{eventId}/guest-presign ──────────────────────────────
    // Browser asks for a short-lived R2 PUT URL. File never touches the server.
    private static async Task<IResult> GuestPresign(
        Guid eventId,
        PresignRequest request,
        AppDbContext db,
        IFileStorageService storage,
        ILoggerFactory loggerFactory,
        CancellationToken ct)
    {
        var logger = loggerFactory.CreateLogger("Streams");

        var ev = await db.EventSet.Where(e => e.Id == eventId).FirstOrDefaultAsync(ct);
        if (ev is null)
        {
            logger.LogWarning("GuestPresign: event {EventId} not found.", eventId);
            return TypedResults.NotFound();
        }
        if (ev.Status is EventStatus.Archived or EventStatus.Cancelled or EventStatus.Completed)
        {
            logger.LogWarning("GuestPresign: event {EventId} rejected — status={Status}.", eventId, ev.Status);
            return TypedResults.BadRequest("This event is no longer accepting uploads.");
        }

        if (ev.FileLimit > 0)
        {
            var currentCount = await db.StreamCircleItemSet.CountAsync(s => s.EventId == eventId, ct);
            if (currentCount >= ev.FileLimit)
            {
                logger.LogWarning("GuestPresign: event {EventId} reached file limit ({Limit}).", eventId, ev.FileLimit);
                return TypedResults.BadRequest($"This event has reached its upload limit of {ev.FileLimit} files.");
            }
        }

        var mime = (request.ContentType ?? "").Split(';')[0].Trim().ToLowerInvariant();
        if (!TryResolveMeta(mime, request.FileName, out var meta))
        {
            logger.LogWarning("GuestPresign: unsupported type '{Mime}' for '{FileName}' event {EventId}.",
                mime, request.FileName, eventId);
            return TypedResults.BadRequest($"Unsupported file type '{mime}'.");
        }

        var maxBytes = meta.st == StreamType.Video ? MaxVideoBytes : MaxImageBytes;
        if (request.FileSizeBytes > maxBytes)
        {
            logger.LogWarning("GuestPresign: '{FileName}' exceeds limit ({Size} > {Max}) for event {EventId}.",
                request.FileName, request.FileSizeBytes, maxBytes, eventId);
            return TypedResults.BadRequest("File exceeds maximum allowed size.");
        }

        var fileId = Guid.CreateVersion7();
        var (ext, _, _) = meta;
        var url = storage.GeneratePresignedUploadUrl(eventId, fileId, ext, mime);

        logger.LogInformation("GuestPresign: URL issued for '{FileName}' ({Mime}, {Size} bytes, fileId={FileId}) event {EventId}.",
            request.FileName, mime, request.FileSizeBytes, fileId, eventId);

        return TypedResults.Ok(new PresignResponse(fileId, new Uri(url), ext));
    }

    // ── POST /api/events/{eventId}/guest-confirm/{fileId} ─────────────────────
    // Browser tells the server the R2 PUT succeeded; create the DB row + thumbnail.
    private static async Task<IResult> GuestConfirm(
        Guid eventId,
        Guid fileId,
        ConfirmUploadRequest request,
        AppDbContext db,
        IFileStorageService storage,
        IServiceScopeFactory scopeFactory,
        TimeProvider time,
        ILoggerFactory loggerFactory,
        CancellationToken ct)
    {
        var logger = loggerFactory.CreateLogger("Streams");

        var ev = await db.EventSet.FirstOrDefaultAsync(e => e.Id == eventId, ct);
        if (ev is null)
        {
            logger.LogWarning("GuestConfirm: event {EventId} not found.", eventId);
            return TypedResults.NotFound();
        }
        if (ev.Status is EventStatus.Archived or EventStatus.Cancelled or EventStatus.Completed)
        {
            logger.LogWarning("GuestConfirm: event {EventId} rejected — status={Status}.", eventId, ev.Status);
            return TypedResults.BadRequest("This event is no longer accepting uploads.");
        }

        var mime = (request.ContentType ?? "").Split(';')[0].Trim().ToLowerInvariant();
        if (!TryResolveMeta(mime, request.FileName, out var meta))
        {
            logger.LogWarning("GuestConfirm: unsupported type '{Mime}' for '{FileName}' event {EventId}.",
                mime, request.FileName, eventId);
            return TypedResults.BadRequest($"Unsupported file type '{mime}'.");
        }

        var entryName = string.IsNullOrWhiteSpace(request.FileName) ? $"{fileId}{request.StoredExtension}" : request.FileName;
        var item = StreamCircleItem.CreateWithId(
            id:              fileId,
            eventId:         eventId,
            name:            entryName,
            storedExtension: request.StoredExtension,
            container:       eventId.ToString(),
            fileSizeBytes:   request.FileSizeBytes,
            time:            time,
            streamType:      meta.st,
            imageType:       meta.it,
            imageSubType:    ImageSubType.Other);

        if (ev.Status == EventStatus.Waiting)
            ev.Activate();

        db.StreamCircleItemSet.Add(item);
        var guestConfirmStats = await db.UserStatsSet.FirstOrDefaultAsync(s => s.UserId == ev.UserId, ct);
        guestConfirmStats?.OnFileUploaded(time.GetUtcNow());
        await db.SaveChangesAsync(CancellationToken.None);

        if (meta.st == StreamType.Image)
            _ = GenerateThumbnailAsync(scopeFactory, eventId, fileId, request.StoredExtension, mime, logger);

        logger.LogInformation("GuestConfirm: SUCCESS '{Name}' ({Mime}, {Size} bytes, fileId={FileId}) for event {EventId}.",
            entryName, mime, request.FileSizeBytes, fileId, eventId);

        return TypedResults.Created($"/api/files/{fileId}", ToFileItem(item));
    }

    // ── GET /api/events/{eventId}/files/download.zip ─────────────────────────
    private static async Task<IResult> DownloadZip(
        Guid eventId,
        AppDbContext db,
        ICurrentUserService currentUser,
        IFileStorageService storage,
        ILoggerFactory loggerFactory,
        CancellationToken ct)
    {
        var logger = loggerFactory.CreateLogger("Streams");
        var auth   = await currentUser.ResolveAsync(ct);

        var belongs = await db.EventSet.AnyAsync(
            e => e.Id == eventId && e.UserId == auth.Id!.Value, ct);
        if (!belongs) return TypedResults.NotFound();

        var items = await db.StreamCircleItemSet
            .AsNoTracking()
            .Where(s => s.EventId == eventId)
            .OrderBy(s => s.CreatedAt)
            .ToListAsync(ct);

        logger.LogInformation("ZIP download started for event {EventId} — {Count} files.", eventId, items.Count);

        // Write directly to the HTTP response stream so nothing is buffered in memory.
        return new ZipStreamResult(items, storage, $"event-{eventId}.zip", logger, ct);
    }

    private sealed class ZipStreamResult(
        IReadOnlyList<StreamCircleItem> items,
        IFileStorageService storage,
        string fileName,
        ILogger logger,
        CancellationToken ct) : IResult
    {
        public async Task ExecuteAsync(HttpContext httpContext)
        {
            httpContext.Response.ContentType = "application/zip";
            httpContext.Response.Headers.Append("Content-Disposition", $"attachment; filename=\"{fileName}\"");

            using var zip  = new ZipArchive(httpContext.Response.Body, ZipArchiveMode.Create, leaveOpen: true);
            var seen       = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var item in items)
            {
                var fileStream = await storage.OpenReadAsync(item.EventId, item.Id, item.StoredExtension, ct);
                if (fileStream is null) continue;

                var baseName  = Path.GetFileNameWithoutExtension(item.Name);
                var entryName = $"{baseName}{item.StoredExtension}";
                var counter   = 1;
                while (!seen.Add(entryName))
                    entryName = $"{baseName}_{counter++}{item.StoredExtension}";

                var entry = zip.CreateEntry(entryName, CompressionLevel.NoCompression);
                await using (fileStream)
                {
#pragma warning disable CA1849 // ZipArchiveEntry has no OpenAsync
                    using var entryStream = entry.Open();
#pragma warning restore CA1849
                    await fileStream.CopyToAsync(entryStream, ct);
                }
            }

            logger.LogInformation("ZIP download complete for {File}.", fileName);
        }
    }

    // ── GET /api/events/{eventId}/live-feed ───────────────────────────────────
    private static async Task<IResult> LiveFeed(
        Guid eventId,
        AppDbContext db,
        CancellationToken ct)
    {
        var ev = await db.EventSet.AsNoTracking()
            .Select(e => new { e.Id, e.Status })
            .FirstOrDefaultAsync(e => e.Id == eventId, ct);

        if (ev is null) return TypedResults.NotFound();

        // Only expose the feed while the event is open for uploads.
        // Closed, completed, and archived events return an empty feed so guests
        // cannot enumerate photos after the event has ended.
        if (ev.Status is EventStatus.Cancelled or EventStatus.Completed or EventStatus.Archived)
            return TypedResults.Ok(Array.Empty<FeedItem>());

        var items = await db.StreamCircleItemSet
            .AsNoTracking()
            .Where(s => s.EventId == eventId && s.StreamType == StreamType.Image)
            .OrderByDescending(s => s.CreatedAt)
            .Take(30)
            .Select(s => new FeedItem(s.Id, s.CreatedAt))
            .ToListAsync(ct);

        return TypedResults.Ok(items);
    }

    // ── Helpers ───────────────────────────────────────────────────────────────
    private static FileItem ToFileItem(StreamCircleItem item) => new(
        Id:                item.Id,
        OriginalName:      item.Name,
        StreamType:        item.StreamType.ToString(),
        FileSizeBytes:     item.FileSizeBytes,
        HasThumbnail:      item.StreamType == StreamType.Image,
        FileUrl:           new Uri($"/api/files/{item.Id}", UriKind.Relative),
        ThumbnailUrl:      new Uri($"/api/files/{item.Id}/thumbnail", UriKind.Relative),
        CreatedAt:         item.CreatedAt,
        DuplicateOfFileId: item.DuplicateOfFileId);

    private static string MimeFromExtension(string ext) => ext.ToLowerInvariant() switch
    {
        ".jpg" or ".jpeg" => "image/jpeg",
        ".png"            => "image/png",
        ".gif"            => "image/gif",
        ".webp"           => "image/webp",
        ".heic"           => "image/heic",
        ".heif"           => "image/heif",
        ".mp4"            => "video/mp4",
        ".mov"            => "video/quicktime",
        ".mpeg"           => "video/mpeg",
        ".avi"            => "video/x-msvideo",
        ".mkv"            => "video/x-matroska",
        _                 => "application/octet-stream",
    };
}
