using System.IO;
using System.IO.Compression;
using SkiaSharp;
using Microsoft.EntityFrameworkCore;
using StreamCircle.App.Contracts.Common;
using StreamCircle.App.Contracts.Files;
using StreamCircle.App.Domain.Enums;
using StreamCircle.App.Domain.Events;
using StreamCircle.App.Domain.Users;
using StreamCircle.App.Infrastructure;
using StreamCircle.App.WebApi.Filters;
using StreamCircle.App.WebApi.Services;
using StreamCircle.App.WebApi.Services.Abstractions;
using static StreamCircle.App.WebApi.Extensions.ApiResultExtensions;

namespace StreamCircle.App.WebApi.EndPoints.Auths;

internal static class StreamEndpointBuilder
{
    private static bool TryResolveMeta(UploadLimits limits, string mime, string fileName,
        out (string ext, StreamType st, ImageType it) meta)
    {
        if (limits.MimeMap.TryGetValue(mime, out var mimeMeta))
        {
            meta = (mimeMeta.Ext, mimeMeta.St, mimeMeta.It);
            return true;
        }

        var fileExt = Path.GetExtension(fileName);
        if (!string.IsNullOrEmpty(fileExt) && limits.ExtMap.TryGetValue(fileExt, out var extMeta))
        {
            meta = (extMeta.Ext, extMeta.St, extMeta.It);
            return true;
        }

        meta = default;
        return false;
    }

    private static string SupportedTypesList(UploadLimits limits) =>
        string.Join(", ", limits.MimeMap.Values.Select(v => v.Ext.TrimStart('.').ToUpperInvariant()).Distinct());

    public static IEndpointRouteBuilder MapStreamEndPoints(this IEndpointRouteBuilder app)
    {
        var files = app.MapGroup("/api/events/{eventId:guid}/files").RequireAuthorization().AddEndpointFilter<ResolvedUserFilter>();

        // Server-side upload (file streams through server → R2)
        files.MapPost("/upload", Upload)
            .WithName("UploadFile")
            .DisableAntiforgery()
            .Produces<ApiResponse<FileItem>>(StatusCodes.Status201Created)
            .Produces<ApiResponse<object?>>(StatusCodes.Status400BadRequest)
            .Produces<ApiResponse<object?>>(StatusCodes.Status404NotFound);

        // Step 1: browser asks server for a presigned upload URL
        files.MapPost("/presign", Presign)
            .WithName("PresignUpload")
            .Produces<ApiResponse<PresignResponse>>()
            .Produces<ApiResponse<object?>>(StatusCodes.Status400BadRequest)
            .Produces<ApiResponse<object?>>(StatusCodes.Status404NotFound);

        // Step 2: browser uploads directly to R2, then calls confirm
        files.MapPost("/{fileId:guid}/confirm", Confirm)
            .WithName("ConfirmUpload")
            .Produces<ApiResponse<FileItem>>(StatusCodes.Status201Created)
            .Produces<ApiResponse<object?>>(StatusCodes.Status400BadRequest)
            .Produces<ApiResponse<object?>>(StatusCodes.Status404NotFound);

        files.MapGet("/", GetFiles)
            .WithName("GetFiles")
            .Produces<ApiResponse<FilePageResponse>>()
            .Produces<ApiResponse<object?>>(StatusCodes.Status404NotFound);

        files.MapGet("/download.zip", DownloadZip)
            .WithName("DownloadEventZip")
            .Produces(StatusCodes.Status200OK, contentType: "application/zip")
            .Produces<ApiResponse<object?>>(StatusCodes.Status404NotFound);

        files.MapDelete("/", BulkDelete)
            .WithName("BulkDeleteFiles")
            .Produces(StatusCodes.Status204NoContent)
            .Produces<ApiResponse<object?>>(StatusCodes.Status404NotFound);

        // Anonymous live feed — shows latest images on the guest upload page
        app.MapGet("/api/events/{eventId:guid}/live-feed", LiveFeed)
            .WithName("LiveFeed")
            .AllowAnonymous()
            .Produces<ApiResponse<IReadOnlyList<FeedItem>>>()
            .Produces<ApiResponse<object?>>(StatusCodes.Status404NotFound);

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
            .Produces<ApiResponse<FileItem>>(StatusCodes.Status201Created)
            .Produces<ApiResponse<object?>>(StatusCodes.Status400BadRequest)
            .Produces<ApiResponse<object?>>(StatusCodes.Status402PaymentRequired)
            .Produces<ApiResponse<object?>>(StatusCodes.Status404NotFound);

        // Anonymous presigned-URL flow: browser uploads directly to R2 (no server bandwidth).
        // Same validation as GuestUpload (event status, file limit, mime/size guards).
        app.MapPost("/api/events/{eventId:guid}/guest-presign", GuestPresign)
            .WithName("GuestPresign")
            .AllowAnonymous()
            .Produces<ApiResponse<PresignResponse>>()
            .Produces<ApiResponse<object?>>(StatusCodes.Status400BadRequest)
            .Produces<ApiResponse<object?>>(StatusCodes.Status402PaymentRequired)
            .Produces<ApiResponse<object?>>(StatusCodes.Status404NotFound);

        app.MapPost("/api/events/{eventId:guid}/guest-confirm/{fileId:guid}", GuestConfirm)
            .WithName("GuestConfirm")
            .AllowAnonymous()
            .Produces<ApiResponse<FileItem>>(StatusCodes.Status201Created)
            .Produces<ApiResponse<object?>>(StatusCodes.Status400BadRequest)
            .Produces<ApiResponse<object?>>(StatusCodes.Status402PaymentRequired)
            .Produces<ApiResponse<object?>>(StatusCodes.Status404NotFound);

        // Edited images (from the in-browser image editor): sent as multipart,
        // normalised server-side with SkiaSharp, then stored to R2.
        app.MapPost("/api/events/{eventId:guid}/guest-upload-edited", GuestUploadEdited)
            .WithName("GuestUploadEdited")
            .DisableAntiforgery()
            .AllowAnonymous()
            .Produces<ApiResponse<FileItem>>(StatusCodes.Status201Created)
            .Produces<ApiResponse<object?>>(StatusCodes.Status400BadRequest)
            .Produces<ApiResponse<object?>>(StatusCodes.Status402PaymentRequired)
            .Produces<ApiResponse<object?>>(StatusCodes.Status404NotFound);

        // Admin image edit — overwrites the existing file in-place (no new DB row).
        app.MapPost("/api/files/{fileId:guid}/overwrite-edit", OverwriteEdit)
            .WithName("OverwriteEdit")
            .RequireAuthorization()
            .AddEndpointFilter<ResolvedUserFilter>()
            .DisableAntiforgery()
            .Produces<ApiResponse<FileItem>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object?>>(StatusCodes.Status400BadRequest)
            .Produces<ApiResponse<object?>>(StatusCodes.Status404NotFound);

        return app;
    }

    // ── POST /api/events/{eventId}/files/upload ───────────────────────────────
    private static async Task<IResult> Upload(
        Guid eventId,
        HttpContext ctx,
        AppDbContext db,
        ICurrentUserService currentUser,
        IUploadSettingsService uploadSettings,
        IFileStorageService storage,
        IThumbnailJobQueue jobQueue,
        TimeProvider time,
        ILoggerFactory loggerFactory,
        CancellationToken ct)
    {
        var logger = loggerFactory.CreateLogger("Streams");
        var auth   = await currentUser.ResolveAsync(ct);
        var limits = await uploadSettings.GetAsync(ct);

        logger.LogInformation("Upload: request received for event {EventId} by user {UserId}.",
            eventId, auth.Id);

        var belongs = await db.EventSet.AnyAsync(
            e => e.Id == eventId && e.UserId == auth.Id!.Value, ct);
        if (!belongs)
        {
            logger.LogWarning("Upload: event {EventId} not found or not owned by user {UserId}.",
                eventId, auth.Id);
            return ApiNotFound("event_not_found", "Event not found.");
        }

        if (!ctx.Request.HasFormContentType)
        {
            logger.LogWarning("Upload: non-multipart request rejected for event {EventId}. ContentType={ContentType}.",
                eventId, ctx.Request.ContentType);
            return ApiBadRequest("multipart_expected", "Expected a multipart/form-data request.");
        }

        var form = await ctx.Request.ReadFormAsync(ct);
        var part = form.Files.GetFile("file");
        if (part is null)
        {
            logger.LogWarning("Upload: no 'file' part in form for event {EventId}. Form fields: {Fields}.",
                eventId, string.Join(",", form.Files.Select(f => f.Name)));
            return ApiBadRequest("no_file", "No file was provided.");
        }

        var mime     = part.ContentType.Split(';')[0].Trim().ToLowerInvariant();
        var fileName = string.IsNullOrWhiteSpace(part.FileName) ? "" : part.FileName;

        logger.LogInformation("Upload: received file '{FileName}' ({Mime}, reported size={Size} bytes) for event {EventId}.",
            fileName, mime, part.Length, eventId);

        if (!TryResolveMeta(limits, mime, fileName, out var meta))
        {
            logger.LogWarning("Upload: unsupported file type '{Mime}' for file '{FileName}' event {EventId}.",
                mime, fileName, eventId);
            return ApiBadRequest("unsupported_file_type", "This file type isn't supported.",
                new() { ["mime"] = mime, ["supported"] = SupportedTypesList(limits) });
        }

        var maxBytes = meta.st == StreamType.Video ? limits.MaxVideoBytes : limits.MaxImageBytes;
        if (part.Length > 0 && part.Length > maxBytes)
        {
            logger.LogWarning("Upload: file '{FileName}' too large ({Size} bytes > {Max} bytes) for event {EventId}.",
                fileName, part.Length, maxBytes, eventId);
            return ApiBadRequest("file_too_large", "This file is too large.",
                new() { ["maxBytes"] = maxBytes.ToString(System.Globalization.CultureInfo.InvariantCulture) });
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
            return ApiBadRequest("file_too_large", "This file is too large.",
                new() { ["maxBytes"] = maxBytes.ToString(System.Globalization.CultureInfo.InvariantCulture) });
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

        jobQueue.Enqueue(new ThumbnailJob(eventId, fileId, ext, mime, imageType, IsVideo: streamType == StreamType.Video));

        logger.LogInformation("Upload: SUCCESS '{Name}' ({Mime}, {Size} bytes, fileId={FileId}) for event {EventId}.",
            entryName, mime, bytes.LongLength, fileId, eventId);
        return ApiCreated($"/api/files/{fileId}", ToFileItem(item));
    }

    // ── POST /api/events/{eventId}/files/presign ──────────────────────────────
    private static async Task<IResult> Presign(
        Guid eventId,
        PresignRequest request,
        AppDbContext db,
        ICurrentUserService currentUser,
        IUploadSettingsService uploadSettings,
        IFileStorageService storage,
        ILoggerFactory loggerFactory,
        CancellationToken ct)
    {
        var logger = loggerFactory.CreateLogger("Streams");
        var auth   = await currentUser.ResolveAsync(ct);
        var limits = await uploadSettings.GetAsync(ct);
        var ev     = await db.EventSet.AnyAsync(
            e => e.Id == eventId && e.UserId == auth.Id!.Value, ct);
        if (!ev) return ApiNotFound("event_not_found", "Event not found.");

        var mime = request.ContentType.Split(';')[0].Trim().ToLowerInvariant();
        if (!TryResolveMeta(limits, mime, request.FileName, out var meta))
            return ApiBadRequest("unsupported_file_type", "This file type isn't supported.",
                new() { ["mime"] = mime, ["supported"] = SupportedTypesList(limits) });

        var maxBytes = meta.st == StreamType.Video ? limits.MaxVideoBytes : limits.MaxImageBytes;
        if (request.FileSizeBytes > maxBytes)
            return ApiBadRequest("file_too_large", "This file is too large.",
                new() { ["maxBytes"] = maxBytes.ToString(System.Globalization.CultureInfo.InvariantCulture) });

        var fileId = Guid.CreateVersion7();
        var (ext, _, _) = meta;

        // For HEIC/HEIF: browser uploads original, server converts to JPEG during confirm
        var uploadContentType = mime;
        var url = storage.GeneratePresignedUploadUrl(eventId, fileId, ext, uploadContentType);

        logger.LogInformation("Presigned URL issued for {FileName} ({Mime}) event {EventId}.",
            request.FileName, mime, eventId);

        return ApiOk(new PresignResponse(fileId, new Uri(url), ext));
    }

    // ── POST /api/events/{eventId}/files/{fileId}/confirm ─────────────────────
    private static async Task<IResult> Confirm(
        Guid eventId,
        Guid fileId,
        ConfirmUploadRequest request,
        AppDbContext db,
        ICurrentUserService currentUser,
        IUploadSettingsService uploadSettings,
        IFileStorageService storage,
        IThumbnailJobQueue jobQueue,
        TimeProvider time,
        ILoggerFactory loggerFactory,
        CancellationToken ct)
    {
        var logger  = loggerFactory.CreateLogger("Streams");
        var auth    = await currentUser.ResolveAsync(ct);
        var limits  = await uploadSettings.GetAsync(ct);
        var belongs = await db.EventSet.AnyAsync(
            e => e.Id == eventId && e.UserId == auth.Id!.Value, ct);
        if (!belongs) return ApiNotFound("event_not_found", "Event not found.");

        var mime = request.ContentType.Split(';')[0].Trim().ToLowerInvariant();
        if (!TryResolveMeta(limits, mime, request.FileName, out var meta))
            return ApiBadRequest("unsupported_file_type", "This file type isn't supported.",
                new() { ["mime"] = mime, ["supported"] = SupportedTypesList(limits) });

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

        jobQueue.Enqueue(new ThumbnailJob(eventId, fileId, request.StoredExtension, mime, meta.it, IsVideo: meta.st == StreamType.Video));

        return ApiCreated($"/api/files/{fileId}", ToFileItem(itemWithId));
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
        if (!belongs) return ApiNotFound("event_not_found", "Event not found.");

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

        return ApiOk(new FilePageResponse([.. items.Select(ToFileItem)], total, page, size));
    }

    // ── DELETE /api/events/{eventId}/files ────────────────────────────────────
    private static async Task<IResult> BulkDelete(
        Guid eventId,
        [Microsoft.AspNetCore.Mvc.FromBody] List<Guid> fileIds,
        AppDbContext db,
        ICurrentUserService currentUser,
        IFileStorageService storage,
        TimeProvider time,
        ILoggerFactory loggerFactory,
        CancellationToken ct)
    {
        var logger  = loggerFactory.CreateLogger("Streams");
        var auth    = await currentUser.ResolveAsync(ct);
        var belongs = await db.EventSet.AnyAsync(
            e => e.Id == eventId && e.UserId == auth.Id!.Value, ct);
        if (!belongs) return ApiNotFound("event_not_found", "Event not found.");

        var items = await db.StreamCircleItemSet
            .Where(s => s.EventId == eventId && fileIds.Contains(s.Id))
            .ToListAsync(ct);

        var userStats = await db.UserStatsSet.FirstOrDefaultAsync(s => s.UserId == auth.Id!.Value, ct);
        var now       = time.GetUtcNow();

        if (userStats is null)
        {
            userStats = UserStats.Create(auth.Id!.Value, time);
            db.UserStatsSet.Add(userStats);
            logger.LogInformation("BulkDelete: initialising UserStats for user {UserId}.", auth.Id!.Value);
        }

        foreach (var item in items)
        {
            await storage.DeleteAsync(eventId, item.Id, item.StoredExtension, ct);
            await storage.DeleteThumbnailAsync(eventId, item.Id, ct);
            db.StreamCircleItemSet.Remove(item);
            userStats.OnFileRemoved(now, item.StreamType);
        }

        await db.SaveChangesAsync(ct);
        logger.LogInformation("Deleted {Count} files from event {EventId}.", items.Count, eventId);
        return TypedResults.NoContent();
    }

    // ── GET /api/files/{fileId} ───────────────────────────────────────────────
    // Only an explicit "?download=1" counts as a download, and only when the caller isn't the
    // event owner. Viewing, previews, video playback/frame capture and the image editor all use
    // this same URL without the flag, so they never inflate the numbers.
    private static async Task<IResult> ServeFile(
        Guid fileId,
        string? download,
        HttpContext httpCtx,
        AppDbContext db,
        ICurrentUserService currentUser,
        IFileStorageService storage,
        TimeProvider time,
        CancellationToken ct)
    {
        var item = await db.StreamCircleItemSet
            .Include(s => s.Event)
            .FirstOrDefaultAsync(s => s.Id == fileId, ct);
        if (item is null) return ApiNotFound("file_not_found", "File not found.");

        // Authenticated event owners can always access their own files.
        // Anonymous requests are allowed only while the event is open for uploads
        // OR while an active gallery share exists for the event.
        var isAuth = httpCtx.User.Identity?.IsAuthenticated == true;
        if (!isAuth && !await IsAnonymousAccessPermitted(item.EventId, item.Event.Status, db, time, ct))
            return ApiNotFound("file_not_found", "File not found.");

        // Taken as a string: a bool parameter would 400 on "?download=1" (bool binding accepts only true/false).
        var isDownload = download is "1" || string.Equals(download, "true", StringComparison.OrdinalIgnoreCase);
        if (isDownload)
        {
            var viewer = await currentUser.ResolveAsync(ct);
            var ownerId = item.Event.UserId;
            if (viewer.Id.Value != ownerId)
            {
                item.IncrementDownloadCount();
                var ownerStats = await db.UserStatsSet.FirstOrDefaultAsync(s => s.UserId == ownerId, CancellationToken.None);
                ownerStats?.OnFileDownloaded(time.GetUtcNow());
                await db.SaveChangesAsync(CancellationToken.None);
            }
        }

        var mime = MimeFromExtension(item.StoredExtension);

        // Downloads and video playback go browser <-> R2 directly, so large files never pass through
        // this server. Downloads get a presigned URL that forces "attachment"; playback uses the CDN
        // URL when configured, else a presigned URL (R2 supports range requests for seeking).
        if (isDownload)
            return TypedResults.Redirect(
                storage.GeneratePresignedDownloadUrl(
                    item.EventId, fileId, item.StoredExtension, TimeSpan.FromHours(1), item.Name),
                permanent: false);

        if (mime.StartsWith("video/", StringComparison.OrdinalIgnoreCase))
            return TypedResults.Redirect(
                storage.GetPublicDownloadUrl(item.EventId, fileId, item.StoredExtension)
                ?? storage.GeneratePresignedDownloadUrl(
                    item.EventId, fileId, item.StoredExtension, TimeSpan.FromHours(4)),
                permanent: false);

        // Images stay proxied: the in-browser image editor fetch()es them and needs same-origin bytes.
        var stream = await storage.OpenReadAsync(item.EventId, fileId, item.StoredExtension, ct);
        if (stream is null) return ApiNotFound("file_not_found", "File not found.");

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
        if (item is null) return ApiNotFound("file_not_found", "File not found.");

        var isAuth = httpCtx.User.Identity?.IsAuthenticated == true;
        if (!isAuth && !await IsAnonymousAccessPermitted(item.EventId, item.Event.Status, db, time, ct))
            return ApiNotFound("file_not_found", "File not found.");

        var stream = await storage.OpenReadThumbnailAsync(item.EventId, fileId, ct)
                  ?? await storage.OpenReadAsync(item.EventId, fileId, item.StoredExtension, ct);
        if (stream is null) return ApiNotFound("file_not_found", "File not found.");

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

    /// <summary>
    /// Guest uploads are blocked until the event creator has paid (i.e. its ShortUrl exists).
    /// Returns an HTTP 402 response, or null if uploads are allowed.
    /// </summary>
    private static async Task<IResult?> CheckPaymentRequiredAsync(
        Guid eventId, AppDbContext db, CancellationToken ct)
    {
        var isPaid = await db.ShortUrlSet.AnyAsync(s => s.EventId == eventId, ct);
        if (isPaid) return null;

        return ApiProblem(StatusCodes.Status402PaymentRequired, "payment_required",
            "Payment for this event hasn't been completed yet, so uploads aren't available.");
    }

    // ── POST /api/events/{eventId}/guest-upload (anonymous) ──────────────────
    private static async Task<IResult> GuestUpload(
        Guid eventId,
        HttpContext ctx,
        AppDbContext db,
        IUploadSettingsService uploadSettings,
        IFileStorageService storage,
        IThumbnailJobQueue jobQueue,
        TimeProvider time,
        ILoggerFactory loggerFactory,
        CancellationToken ct)
    {
        var logger = loggerFactory.CreateLogger("Streams");
        var limits = await uploadSettings.GetAsync(ct);

        // The caller's IP address is personal data and is deliberately not logged.
        logger.LogInformation("GuestUpload: request received for event {EventId}.", eventId);

        var ev = await db.EventSet
            .FirstOrDefaultAsync(e => e.Id == eventId, ct);
        if (ev is null)
        {
            logger.LogWarning("GuestUpload: event {EventId} not found.", eventId);
            return ApiNotFound("event_not_found", "Event not found.");
        }
        if (ev.Status is EventStatus.Archived or EventStatus.Cancelled or EventStatus.Completed)
        {
            logger.LogWarning("GuestUpload: event {EventId} rejected — status is {Status}.", eventId, ev.Status);
            return ApiBadRequest("event_closed", "This event is no longer accepting uploads.");
        }

        var paymentCheck = await CheckPaymentRequiredAsync(eventId, db, ct);
        if (paymentCheck is not null)
        {
            logger.LogWarning("GuestUpload: event {EventId} rejected — payment not completed.", eventId);
            return paymentCheck;
        }

        // Enforce file limit set by the event's plan (0 = unlimited)
        if (ev.FileLimit > 0)
        {
            var currentCount = await db.StreamCircleItemSet.CountAsync(s => s.EventId == eventId, ct);
            if (currentCount >= ev.FileLimit)
            {
                logger.LogWarning("GuestUpload: event {EventId} has reached its file limit ({Limit}).", eventId, ev.FileLimit);
                return ApiBadRequest("upload_limit_reached", $"This event has reached its upload limit of {ev.FileLimit} files.",
                    new() { ["limit"] = ev.FileLimit.ToString(System.Globalization.CultureInfo.InvariantCulture) });
            }
        }

        if (!ctx.Request.HasFormContentType)
        {
            logger.LogWarning("GuestUpload: non-multipart request rejected for event {EventId}. ContentType={ContentType}.",
                eventId, ctx.Request.ContentType);
            return ApiBadRequest("multipart_expected", "Expected a multipart/form-data request.");
        }

        var form = await ctx.Request.ReadFormAsync(ct);
        var part = form.Files.GetFile("file");
        if (part is null)
        {
            logger.LogWarning("GuestUpload: no 'file' part in form for event {EventId}. Form fields: {Fields}.",
                eventId, string.Join(",", form.Files.Select(f => f.Name)));
            return ApiBadRequest("no_file", "No file was provided.");
        }

        var mime = part.ContentType.Split(';')[0].Trim().ToLowerInvariant();
        // Use filename as fallback when browser sends no/empty filename
        var fileName = string.IsNullOrWhiteSpace(part.FileName) ? "" : part.FileName;

        logger.LogInformation("GuestUpload: received file '{FileName}' ({Mime}, reported size={Size} bytes) for event {EventId}.",
            fileName, mime, part.Length, eventId);

        if (!TryResolveMeta(limits, mime, fileName, out var meta))
        {
            logger.LogWarning("GuestUpload: unsupported file type '{Mime}' for file '{FileName}' event {EventId}.",
                mime, fileName, eventId);
            return ApiBadRequest("unsupported_file_type", "This file type isn't supported.",
                new() { ["mime"] = mime, ["supported"] = SupportedTypesList(limits) });
        }

        var maxBytes = meta.st == StreamType.Video ? limits.MaxVideoBytes : limits.MaxImageBytes;
        // part.Length is -1 on mobile when the browser omits Content-Length for the part.
        // Reject only when the reported size is known and over the limit.
        if (part.Length > 0 && part.Length > maxBytes)
        {
            logger.LogWarning("GuestUpload: file '{FileName}' too large ({Size} bytes > {Max} bytes) for event {EventId}.",
                fileName, part.Length, maxBytes, eventId);
            return ApiBadRequest("file_too_large", "This file is too large.",
                new() { ["maxBytes"] = maxBytes.ToString(System.Globalization.CultureInfo.InvariantCulture) });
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
            return ApiBadRequest("file_too_large", "This file is too large.",
                new() { ["maxBytes"] = maxBytes.ToString(System.Globalization.CultureInfo.InvariantCulture) });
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

        jobQueue.Enqueue(new ThumbnailJob(eventId, fileId, ext, mime, imageType, IsVideo: streamType == StreamType.Video));

        logger.LogInformation("GuestUpload: SUCCESS '{Name}' ({Mime}, {Size} bytes, fileId={FileId}) for event {EventId}.",
            entryName, mime, bytes.LongLength, fileId, eventId);
        return ApiCreated($"/api/files/{fileId}", ToFileItem(item));
    }

    // ── POST /api/events/{eventId}/guest-presign ──────────────────────────────
    // Browser asks for a short-lived R2 PUT URL. File never touches the server.
    private static async Task<IResult> GuestPresign(
        Guid eventId,
        PresignRequest request,
        AppDbContext db,
        IUploadSettingsService uploadSettings,
        IFileStorageService storage,
        ILoggerFactory loggerFactory,
        CancellationToken ct)
    {
        var logger = loggerFactory.CreateLogger("Streams");
        var limits = await uploadSettings.GetAsync(ct);

        var ev = await db.EventSet.Where(e => e.Id == eventId).FirstOrDefaultAsync(ct);
        if (ev is null)
        {
            logger.LogWarning("GuestPresign: event {EventId} not found.", eventId);
            return ApiNotFound("event_not_found", "Event not found.");
        }
        if (ev.Status is EventStatus.Archived or EventStatus.Cancelled or EventStatus.Completed)
        {
            logger.LogWarning("GuestPresign: event {EventId} rejected — status={Status}.", eventId, ev.Status);
            return ApiBadRequest("event_closed", "This event is no longer accepting uploads.");
        }

        var paymentCheck = await CheckPaymentRequiredAsync(eventId, db, ct);
        if (paymentCheck is not null)
        {
            logger.LogWarning("GuestPresign: event {EventId} rejected — payment not completed.", eventId);
            return paymentCheck;
        }

        if (ev.FileLimit > 0)
        {
            var currentCount = await db.StreamCircleItemSet.CountAsync(s => s.EventId == eventId, ct);
            if (currentCount >= ev.FileLimit)
            {
                logger.LogWarning("GuestPresign: event {EventId} reached file limit ({Limit}).", eventId, ev.FileLimit);
                return ApiBadRequest("upload_limit_reached", $"This event has reached its upload limit of {ev.FileLimit} files.",
                    new() { ["limit"] = ev.FileLimit.ToString(System.Globalization.CultureInfo.InvariantCulture) });
            }
        }

        var mime = (request.ContentType ?? "").Split(';')[0].Trim().ToLowerInvariant();
        if (!TryResolveMeta(limits, mime, request.FileName, out var meta))
        {
            logger.LogWarning("GuestPresign: unsupported type '{Mime}' for '{FileName}' event {EventId}.",
                mime, request.FileName, eventId);
            return ApiBadRequest("unsupported_file_type", "This file type isn't supported.",
                new() { ["mime"] = mime, ["supported"] = SupportedTypesList(limits) });
        }

        var maxBytes = meta.st == StreamType.Video ? limits.MaxVideoBytes : limits.MaxImageBytes;
        if (request.FileSizeBytes > maxBytes)
        {
            logger.LogWarning("GuestPresign: '{FileName}' exceeds limit ({Size} > {Max}) for event {EventId}.",
                request.FileName, request.FileSizeBytes, maxBytes, eventId);
            return ApiBadRequest("file_too_large", "This file is too large.",
                new() { ["maxBytes"] = maxBytes.ToString(System.Globalization.CultureInfo.InvariantCulture) });
        }

        var fileId = Guid.CreateVersion7();
        var (ext, _, _) = meta;
        var url = storage.GeneratePresignedUploadUrl(eventId, fileId, ext, mime);

        logger.LogInformation("GuestPresign: URL issued for '{FileName}' ({Mime}, {Size} bytes, fileId={FileId}) event {EventId}.",
            request.FileName, mime, request.FileSizeBytes, fileId, eventId);

        return ApiOk(new PresignResponse(fileId, new Uri(url), ext));
    }

    // ── POST /api/events/{eventId}/guest-confirm/{fileId} ─────────────────────
    // Browser tells the server the R2 PUT succeeded; create the DB row + thumbnail.
    private static async Task<IResult> GuestConfirm(
        Guid eventId,
        Guid fileId,
        ConfirmUploadRequest request,
        AppDbContext db,
        IUploadSettingsService uploadSettings,
        IFileStorageService storage,
        IThumbnailJobQueue jobQueue,
        TimeProvider time,
        ILoggerFactory loggerFactory,
        CancellationToken ct)
    {
        var logger = loggerFactory.CreateLogger("Streams");
        var limits = await uploadSettings.GetAsync(ct);

        var ev = await db.EventSet.FirstOrDefaultAsync(e => e.Id == eventId, ct);
        if (ev is null)
        {
            logger.LogWarning("GuestConfirm: event {EventId} not found.", eventId);
            return ApiNotFound("event_not_found", "Event not found.");
        }
        if (ev.Status is EventStatus.Archived or EventStatus.Cancelled or EventStatus.Completed)
        {
            logger.LogWarning("GuestConfirm: event {EventId} rejected — status={Status}.", eventId, ev.Status);
            return ApiBadRequest("event_closed", "This event is no longer accepting uploads.");
        }

        var paymentCheck = await CheckPaymentRequiredAsync(eventId, db, ct);
        if (paymentCheck is not null)
        {
            logger.LogWarning("GuestConfirm: event {EventId} rejected — payment not completed.", eventId);
            return paymentCheck;
        }

        var mime = (request.ContentType ?? "").Split(';')[0].Trim().ToLowerInvariant();
        if (!TryResolveMeta(limits, mime, request.FileName, out var meta))
        {
            logger.LogWarning("GuestConfirm: unsupported type '{Mime}' for '{FileName}' event {EventId}.",
                mime, request.FileName, eventId);
            return ApiBadRequest("unsupported_file_type", "This file type isn't supported.",
                new() { ["mime"] = mime, ["supported"] = SupportedTypesList(limits) });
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

        jobQueue.Enqueue(new ThumbnailJob(eventId, fileId, request.StoredExtension, mime, meta.it, IsVideo: meta.st == StreamType.Video));

        logger.LogInformation("GuestConfirm: SUCCESS '{Name}' ({Mime}, {Size} bytes, fileId={FileId}) for event {EventId}.",
            entryName, mime, request.FileSizeBytes, fileId, eventId);

        return ApiCreated($"/api/files/{fileId}", ToFileItem(item));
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
        if (!belongs) return ApiNotFound("event_not_found", "Event not found.");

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

        if (ev is null) return ApiNotFound("event_not_found", "Event not found.");

        // Only expose the feed while the event is open for uploads.
        // Closed, completed, and archived events return an empty feed so guests
        // cannot enumerate photos after the event has ended.
        if (ev.Status is EventStatus.Cancelled or EventStatus.Completed or EventStatus.Archived)
            return ApiOk<IReadOnlyList<FeedItem>>([]);

        var items = await db.StreamCircleItemSet
            .AsNoTracking()
            .Where(s => s.EventId == eventId && s.StreamType == StreamType.Image)
            .OrderByDescending(s => s.CreatedAt)
            .Take(30)
            .Select(s => new FeedItem(s.Id, s.CreatedAt))
            .ToListAsync(ct);

        return ApiOk<IReadOnlyList<FeedItem>>(items);
    }

    // ── POST /api/files/{fileId}/overwrite-edit ───────────────────────────────
    // Admin-only: replaces the R2 object and DB record in-place. No new row is
    // created, so the file count and limits are unaffected.
    private static async Task<IResult> OverwriteEdit(
        Guid fileId,
        HttpContext ctx,
        AppDbContext db,
        ICurrentUserService currentUser,
        IFileStorageService storage,
        IThumbnailJobQueue jobQueue,
        IUploadSettingsService uploadSettings,
        ILoggerFactory loggerFactory,
        CancellationToken ct)
    {
        var logger = loggerFactory.CreateLogger("Streams");
        var auth   = await currentUser.ResolveAsync(ct);

        var item = await db.StreamCircleItemSet
            .Include(s => s.Event)
            .FirstOrDefaultAsync(s => s.Id == fileId, ct);

        if (item is null || item.Event.UserId != auth.Id!.Value)
            return ApiNotFound("file_not_found", "File not found.");

        if (!ctx.Request.HasFormContentType)
            return ApiBadRequest("multipart_expected", "Expected a multipart/form-data request.");

        var form = await ctx.Request.ReadFormAsync(ct);
        var part = form.Files.GetFile("file");
        if (part is null)
            return ApiBadRequest("no_file", "No file was provided.");

        var limits = await uploadSettings.GetAsync(ct);
        if (part.Length > 0 && part.Length > limits.MaxImageBytes)
            return ApiBadRequest("file_too_large", "This file is too large.",
                new() { ["maxBytes"] = limits.MaxImageBytes.ToString(System.Globalization.CultureInfo.InvariantCulture) });

        await using var srcStream = part.OpenReadStream();
        byte[] normalized;
        try
        {
            normalized = await NormalizeEditedImageAsync(srcStream, ct);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "OverwriteEdit: SkiaSharp normalisation failed for file {FileId}.", fileId);
            return ApiBadRequest("processing_failed", "The image could not be processed.");
        }

        const string newExt = ".jpg";

        // Delete the old R2 object if the extension changes (e.g. .png → .jpg).
        if (!string.Equals(item.StoredExtension, newExt, StringComparison.OrdinalIgnoreCase))
            await storage.DeleteAsync(item.EventId, fileId, item.StoredExtension, ct);

        await storage.SaveAsync(item.EventId, fileId, newExt, new MemoryStream(normalized), ct);

        // Invalidate the stale thumbnail so the job regenerates it.
        await storage.DeleteThumbnailAsync(item.EventId, fileId, ct);

        item.OverwriteContent(newExt, normalized.LongLength);
        await db.SaveChangesAsync(CancellationToken.None);

        jobQueue.Enqueue(new ThumbnailJob(item.EventId, fileId, newExt, "image/jpeg", item.ImageType));

        logger.LogInformation(
            "OverwriteEdit: SUCCESS fileId={FileId} eventId={EventId} newSize={Size}.",
            fileId, item.EventId, normalized.LongLength);

        return ApiOk(ToFileItem(item));
    }

    // ── POST /api/events/{eventId}/guest-upload-edited ────────────────────────
    // Receives an edited image blob (multipart), normalises it with SkiaSharp
    // (caps dimensions to 3840 px, re-encodes as JPEG 88), then stores to R2.
    private static async Task<IResult> GuestUploadEdited(
        Guid eventId,
        HttpContext ctx,
        AppDbContext db,
        IUploadSettingsService uploadSettings,
        IFileStorageService storage,
        IThumbnailJobQueue jobQueue,
        TimeProvider time,
        ILoggerFactory loggerFactory,
        CancellationToken ct)
    {
        var logger = loggerFactory.CreateLogger("Streams");
        var limits = await uploadSettings.GetAsync(ct);

        var ev = await db.EventSet.FirstOrDefaultAsync(e => e.Id == eventId, ct);
        if (ev is null) return ApiNotFound("event_not_found", "Event not found.");
        if (ev.Status is EventStatus.Archived or EventStatus.Cancelled or EventStatus.Completed)
            return ApiBadRequest("event_closed", "This event is no longer accepting uploads.");

        var paymentCheck = await CheckPaymentRequiredAsync(eventId, db, ct);
        if (paymentCheck is not null) return paymentCheck;

        if (ev.FileLimit > 0)
        {
            var count = await db.StreamCircleItemSet.CountAsync(s => s.EventId == eventId, ct);
            if (count >= ev.FileLimit)
                return ApiBadRequest("upload_limit_reached",
                    $"This event has reached its upload limit of {ev.FileLimit} files.",
                    new() { ["limit"] = ev.FileLimit.ToString(System.Globalization.CultureInfo.InvariantCulture) });
        }

        if (!ctx.Request.HasFormContentType)
            return ApiBadRequest("multipart_expected", "Expected a multipart/form-data request.");

        var form = await ctx.Request.ReadFormAsync(ct);
        var part = form.Files.GetFile("file");
        if (part is null) return ApiBadRequest("no_file", "No file was provided.");

        var mime     = part.ContentType.Split(';')[0].Trim().ToLowerInvariant();
        var fileName = string.IsNullOrWhiteSpace(part.FileName) ? "" : part.FileName;

        if (!TryResolveMeta(limits, mime, fileName, out var meta) || meta.st != StreamType.Image)
            return ApiBadRequest("unsupported_file_type", "Only image files are accepted for edited uploads.",
                new() { ["mime"] = mime });

        if (part.Length > 0 && part.Length > limits.MaxImageBytes)
            return ApiBadRequest("file_too_large", "This file is too large.",
                new() { ["maxBytes"] = limits.MaxImageBytes.ToString(System.Globalization.CultureInfo.InvariantCulture) });

        await using var srcStream = part.OpenReadStream();
        byte[] normalized;
        try
        {
            normalized = await NormalizeEditedImageAsync(srcStream, ct);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "GuestUploadEdited: SkiaSharp normalisation failed for event {EventId}.", eventId);
            return ApiBadRequest("processing_failed", "The image could not be processed.");
        }

        if (normalized.LongLength > limits.MaxImageBytes)
            return ApiBadRequest("file_too_large", "This file is too large after processing.",
                new() { ["maxBytes"] = limits.MaxImageBytes.ToString(System.Globalization.CultureInfo.InvariantCulture) });

        var fileId          = Guid.CreateVersion7();
        const string ext    = ".jpg";
        const string outMime = "image/jpeg";

        await storage.SaveAsync(eventId, fileId, ext, new MemoryStream(normalized), ct);

        var entryName = string.IsNullOrWhiteSpace(fileName)
            ? $"{fileId}.jpg"
            : Path.GetFileNameWithoutExtension(fileName) + ".jpg";

        var item = StreamCircleItem.CreateWithId(
            id:              fileId,
            eventId:         eventId,
            name:            entryName,
            storedExtension: ext,
            container:       eventId.ToString(),
            fileSizeBytes:   normalized.LongLength,
            time:            time,
            streamType:      StreamType.Image,
            imageType:       meta.it,
            imageSubType:    ImageSubType.Other);

        if (ev.Status == EventStatus.Waiting) ev.Activate();

        db.StreamCircleItemSet.Add(item);
        var stats = await db.UserStatsSet.FirstOrDefaultAsync(s => s.UserId == ev.UserId, ct);
        stats?.OnFileUploaded(time.GetUtcNow());
        await db.SaveChangesAsync(CancellationToken.None);

        jobQueue.Enqueue(new ThumbnailJob(eventId, fileId, ext, outMime, meta.it));

        logger.LogInformation(
            "GuestUploadEdited: SUCCESS '{Name}' ({Size} bytes, fileId={FileId}) for event {EventId}.",
            entryName, normalized.LongLength, fileId, eventId);

        return ApiCreated($"/api/files/{fileId}", ToFileItem(item));
    }

    // Decodes the image, resizes if any dimension exceeds 3840 px, then re-encodes
    // as JPEG at quality 88. Falls back to the raw bytes if SkiaSharp can't decode.
    private static async Task<byte[]> NormalizeEditedImageAsync(Stream source, CancellationToken ct)
    {
        const int MaxPx   = 3840;
        const int Quality = 88;

        var buf = new MemoryStream();
        await source.CopyToAsync(buf, ct);
        buf.Position = 0;

        return await Task.Run(() =>
        {
            using var codec = SKCodec.Create(buf);
            if (codec is null) { buf.Position = 0; return buf.ToArray(); }

            using var src = SKBitmap.Decode(codec);
            if (src is null) { buf.Position = 0; return buf.ToArray(); }

            SKBitmap bitmap;
            bool resized = false;
            if (src.Width > MaxPx || src.Height > MaxPx)
            {
                float scale = Math.Min((float)MaxPx / src.Width, (float)MaxPx / src.Height);
                var   info  = new SKImageInfo((int)(src.Width * scale), (int)(src.Height * scale));
                bitmap  = src.Resize(info, SKSamplingOptions.Default) ?? src;
                resized = bitmap != src;
            }
            else
            {
                bitmap = src;
            }

            try
            {
                using var image   = SKImage.FromBitmap(bitmap);
                using var encoded = image.Encode(SKEncodedImageFormat.Jpeg, Quality);
                return encoded.ToArray();
            }
            finally
            {
                if (resized) bitmap.Dispose();
            }
        }, ct);
    }

    // ── Helpers ───────────────────────────────────────────────────────────────
    private static FileItem ToFileItem(StreamCircleItem item) => new(
        Id:                item.Id,
        OriginalName:      item.Name,
        StreamType:        item.StreamType.ToString(),
        FileSizeBytes:     item.FileSizeBytes,
        HasThumbnail:      item.StreamType == StreamType.Image || item.ThumbnailReady,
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
