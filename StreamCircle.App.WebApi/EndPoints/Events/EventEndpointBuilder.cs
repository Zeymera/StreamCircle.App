using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Stripe;
using StreamCircle.App.Contracts.Common;
using StreamCircle.App.Contracts.Events.Requests;
using StreamCircle.App.Contracts.Events.Responses;
using StreamCircle.App.Contracts.Files;
using StreamCircle.App.Domain.AppSettings;
using StreamCircle.App.Domain.Enums;
using StreamCircle.App.Domain.Events;
using StreamCircle.App.Domain.Users;
using StreamCircle.App.Infrastructure;
using StreamCircle.App.WebApi.Extensions;
using StreamCircle.App.WebApi.Filters;
using StreamCircle.App.WebApi.Services;
using StreamCircle.App.WebApi.Services.Abstractions;
using static StreamCircle.App.WebApi.Extensions.ApiResultExtensions;

namespace StreamCircle.App.WebApi.EndPoints.Events;

internal static class EventEndpointBuilder
{
    public static void MapEventEndPoints(this IEndpointRouteBuilder app)
    {
        var events = app.MapGroup("/api/events").RequireAuthorization().AddEndpointFilter<ResolvedUserFilter>();

        events.MapGet("/", GetAll)
            .WithName("GetEvents")
            .Produces<ApiResponse<IReadOnlyList<EventListItem>>>();

        events.MapPost("/", Create)
            .WithName("CreateEvent")
            .AddEndpointFilter<ValidationFilter<CreateEventRequest>>()
            .Produces<ApiResponse<EventListItem>>(StatusCodes.Status201Created)
            .Produces<ApiResponse<object?>>(StatusCodes.Status400BadRequest)
            .Produces<ApiResponse<object?>>(StatusCodes.Status401Unauthorized);

        events.MapGet("/{id:guid}", GetById)
            .WithName("GetEventById")
            .Produces<ApiResponse<EventResponse>>()
            .Produces<ApiResponse<object?>>(StatusCodes.Status404NotFound);

        events.MapPut("/{id:guid}", Update)
            .WithName("UpdateEvent")
            .AddEndpointFilter<ValidationFilter<UpdateEventRequest>>()
            .Produces<ApiResponse<EventListItem>>()
            .Produces<ApiResponse<object?>>(StatusCodes.Status400BadRequest)
            .Produces<ApiResponse<object?>>(StatusCodes.Status404NotFound);

        events.MapDelete("/{id:guid}", Delete)
            .WithName("DeleteEvent")
            .Produces(StatusCodes.Status204NoContent)
            .Produces<ApiResponse<object?>>(StatusCodes.Status400BadRequest)
            .Produces<ApiResponse<object?>>(StatusCodes.Status404NotFound)
            .Produces<ApiResponse<object?>>(StatusCodes.Status409Conflict);

        events.MapGet("/{id:guid}/stats", GetStats)
            .WithName("GetEventStats")
            .Produces<ApiResponse<EventFileStats>>()
            .Produces<ApiResponse<object?>>(StatusCodes.Status404NotFound);

        events.MapGet("/{id:guid}/analytics", GetAnalytics)
            .WithName("GetEventAnalytics")
            .Produces<ApiResponse<EventAnalyticsResponse>>()
            .Produces<ApiResponse<object?>>(StatusCodes.Status404NotFound);

        events.MapPost("/{id:guid}/cancel", Cancel)
            .WithName("CancelEvent")
            .Produces<ApiResponse<EventListItem>>()
            .Produces<ApiResponse<object?>>(StatusCodes.Status400BadRequest)
            .Produces<ApiResponse<object?>>(StatusCodes.Status404NotFound);

        events.MapPost("/{id:guid}/archive", Archive)
            .WithName("ArchiveEvent")
            .Produces<ApiResponse<EventListItem>>()
            .Produces<ApiResponse<object?>>(StatusCodes.Status400BadRequest)
            .Produces<ApiResponse<object?>>(StatusCodes.Status404NotFound);

        events.MapGet("/{id:guid}/qr.png", GetQrPng)
            .WithName("GetEventQrPng")
            .Produces<byte[]>(contentType: "image/png")
            .Produces<ApiResponse<object?>>(StatusCodes.Status404NotFound);

        events.MapPost("/{id:guid}/cover", UploadCover)
            .WithName("UploadEventCover")
            .DisableAntiforgery()
            .Produces(StatusCodes.Status204NoContent)
            .Produces<ApiResponse<object?>>(StatusCodes.Status400BadRequest)
            .Produces<ApiResponse<object?>>(StatusCodes.Status404NotFound);

        events.MapPost("/{id:guid}/ai-cover", GenerateAiCover)
            .WithName("GenerateEventAiCover")
            .Produces<ApiResponse<AiCoverOptionsResponse>>()
            .Produces<ApiResponse<object?>>(StatusCodes.Status404NotFound);

        events.MapPost("/{id:guid}/ai-cover/apply", ApplyAiCover)
            .WithName("ApplyEventAiCover")
            .Produces(StatusCodes.Status204NoContent)
            .Produces<ApiResponse<object?>>(StatusCodes.Status400BadRequest)
            .Produces<ApiResponse<object?>>(StatusCodes.Status404NotFound);

        events.MapPost("/{id:guid}/share-email", ShareEmail)
            .WithName("ShareEventEmail")
            .Produces(StatusCodes.Status204NoContent)
            .Produces<ApiResponse<object?>>(StatusCodes.Status400BadRequest)
            .Produces<ApiResponse<object?>>(StatusCodes.Status404NotFound);

        // Serve cover image from DB — anonymous
        app.MapGet("/api/events/{id:guid}/cover-image", ServeCoverImage)
            .WithName("ServeEventCoverImage")
            .AllowAnonymous();

        // Anonymous — poster PNG: cover image + event info + QR code in one downloadable image
        app.MapGet("/api/events/{id:guid}/poster", GetPoster)
            .WithName("GetEventPoster")
            .AllowAnonymous()
            .Produces<byte[]>(contentType: "image/png");

        // Anonymous — used by the guest upload page to display event name and cover image
        app.MapGet("/api/events/{id:guid}/public", GetPublic)
            .WithName("GetEventPublic")
            .AllowAnonymous()
            .Produces<ApiResponse<EventPublicInfo>>()
            .Produces<ApiResponse<object?>>(StatusCodes.Status404NotFound);
    }

    // ── GET /api/events ───────────────────────────────────────────────────────
    private static async Task<Ok<ApiResponse<IReadOnlyList<EventListItem>>>> GetAll(
        AppDbContext db, ICurrentUserService currentUser, 
        ILoggerFactory loggerFactory, CancellationToken ct)
    {
        var logger = loggerFactory.CreateLogger("Events");
        var ctx = await currentUser.ResolveAsync(ct);    
        var items = await db.EventSet
            .AsNoTracking()
            .Where(e => e.UserId == ctx.Id.Value)
            .OrderByDescending(e => e.DateTime)
            .Select(e => new
            {
                Event     = e,
                FileCount = db.StreamCircleItemSet.Count(s => s.EventId == e.Id),
                IsPaid    = db.ShortUrlSet.Any(s => s.EventId == e.Id)
            })
            .ToListAsync(ct);

        var result = items.Select(x => ToListItem(x.Event, x.FileCount, x.IsPaid)).ToList();

        logger.LogDebug("GetAll: returned {Count} events for user {UserId}.", result.Count, ctx.Id.Value);
        return ApiOk<IReadOnlyList<EventListItem>>(result);
    }

    // ── POST /api/events ──────────────────────────────────────────────────────
    private static async Task<IResult> Create(
        CreateEventRequest request,
        AppDbContext db,
        ICurrentUserService currentUser,
        IFileStorageService storage,
        TimeProvider time,
        ILoggerFactory loggerFactory,
        CancellationToken ct)
    {
        var logger = loggerFactory.CreateLogger("Events");
        var ctx = await currentUser.ResolveAsync(ct);

        var ev = StreamCircle.App.Domain.Events.Event.Create(ctx.Id.Value, request.Name, request.EventHeader,
            request.DateTime.ToUniversalTime(), request.Address, request.Description,
            request.Occasion);

        db.EventSet.Add(ev);

        var stats = await db.UserStatsSet.FirstOrDefaultAsync(s => s.UserId == ctx.Id.Value, ct);
        if (stats is null)
        {
            stats = UserStats.Create(ctx.Id.Value, time);
            db.UserStatsSet.Add(stats);
            logger.LogInformation("Create: initialising UserStats for new user {UserId}.", ctx.Id.Value);
        }
        stats.OnEventAdded(time.GetUtcNow());

        await db.SaveChangesAsync(ct);

        // Initialise the event's R2 folder with a placeholder object so the
        // {eventId}/ prefix exists before any files are uploaded.
        _ = storage.InitFolderAsync(ev.Id, ct);

        logger.LogInformation("Event {EventId} created by user {UserId}. Awaiting payment.",
            ev.Id, ctx.Id.Value);

        return ApiCreated($"/api/events/{ev.Id}", ToListItem(ev, 0, isPaid: false));
    }

    // ── GET /api/events/{id} ──────────────────────────────────────────────────
    private static async Task<Results<Ok<ApiResponse<EventResponse>>, NotFound<ApiResponse<object?>>>> GetById(
        Guid id,
        AppDbContext db, ICurrentUserService currentUser,
        IQrCodeGeneratorService qrService, ILoggerFactory loggerFactory, CancellationToken ct)
    {
        var logger = loggerFactory.CreateLogger("Events");
        var ctx    = await currentUser.ResolveAsync(ct);
        var ev = await db.EventSet
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == id && e.UserId == ctx.Id!.Value, ct);

        if (ev is null)
        {
            logger.LogWarning("GetById: event {EventId} not found for user {UserId}.", id, ctx.Id!.Value);
            return ApiNotFound("event_not_found", "Event not found.");
        }

        var fileCount = await db.StreamCircleItemSet.CountAsync(s => s.EventId == id, ct);

        var shortUrl = await db.ShortUrlSet.AsNoTracking()
            .FirstOrDefaultAsync(s => s.EventId == id, ct);

        string? qrBase64   = null;
        string? contentUrl = shortUrl?.GeneratedUrl?.ToString();
        if (!string.IsNullOrEmpty(contentUrl))
        {
            var base64 = qrService.GenerateQrCode(contentUrl);
            qrBase64   = $"data:image/png;base64,{base64}";
        }

        string? coverBase64 = ev.CoverImageData is not null
            ? $"data:{ev.CoverContentType ?? "image/jpeg"};base64,{Convert.ToBase64String(ev.CoverImageData)}"
            : null;

        logger.LogDebug("GetById: event {EventId} served. FileCount={FileCount}.", id, fileCount);
        return ApiOk(ToResponse(ev, fileCount, qrBase64, contentUrl, coverBase64));
    }

    // ── PUT /api/events/{id} ──────────────────────────────────────────────────
    private static async Task<Results<Ok<ApiResponse<EventListItem>>, NotFound<ApiResponse<object?>>, BadRequest<ApiResponse<object?>>>> Update(
        Guid id,
        UpdateEventRequest request,
        AppDbContext db, ICurrentUserService currentUser, ILoggerFactory loggerFactory, CancellationToken ct)
    {
        var logger = loggerFactory.CreateLogger("Events");
        var ctx    = await currentUser.ResolveAsync(ct);
        var ev = await db.EventSet
            .FirstOrDefaultAsync(e => e.Id == id && e.UserId == ctx.Id!.Value, ct);

        if (ev is null)
        {
            logger.LogWarning("Update: event {EventId} not found for user {UserId}.", id, ctx.Id!.Value);
            return ApiNotFound("event_not_found", "Event not found.");
        }

        if (!ev.CanBeEdited)
        {
            logger.LogWarning("Update: event {EventId} cannot be edited (status={Status}).", id, ev.Status);
            return ApiBadRequest("event_not_editable", "This event can no longer be edited.");
        }

        ev.Update(request.Name, request.EventHeader, request.DateTime.ToUniversalTime(), request.Address, request.Description, request.Occasion);
        await db.SaveChangesAsync(ct);

        var fileCount = await db.StreamCircleItemSet.CountAsync(s => s.EventId == id, ct);
        var isPaid    = await db.ShortUrlSet.AnyAsync(s => s.EventId == id, ct);

        logger.LogInformation("Event {EventId} updated by user {UserId}.", id, ctx.Id!.Value);
        return ApiOk(ToListItem(ev, fileCount, isPaid));
    }

    // ── DELETE /api/events/{id} ───────────────────────────────────────────────
    private static async Task<Results<NoContent, NotFound<ApiResponse<object?>>, BadRequest<ApiResponse<object?>>, Conflict<ApiResponse<object?>>>> Delete(
        Guid id,
        AppDbContext db, ICurrentUserService currentUser,
        IFileStorageService storage,
        IEmailService emailService,
        IOptions<StripeOptions> stripeOpts,
        TimeProvider time,
        ILoggerFactory loggerFactory, CancellationToken ct)
    {
        var logger = loggerFactory.CreateLogger("Events");
        var ctx    = await currentUser.ResolveAsync(ct);
        var ev = await db.EventSet
            .FirstOrDefaultAsync(e => e.Id == id && e.UserId == ctx.Id!.Value, ct);

        if (ev is null)
        {
            logger.LogWarning("Delete: event {EventId} not found for user {UserId}.", id, ctx.Id!.Value);
            return ApiNotFound("event_not_found", "Event not found.");
        }

        // Once files have been uploaded, deletion must go through support so the
        // refund and any uploaded media can be handled together.
        var hasFiles = await db.StreamCircleItemSet.AnyAsync(s => s.EventId == id, ct);
        if (hasFiles)
        {
            logger.LogWarning("Delete: event {EventId} has uploaded files — deletion blocked, support contact required.", id);
            return ApiConflict("event_has_files", "Event cannot be deleted while it has files.");
        }

        if (!ev.CanBeDeleted)
        {
            logger.LogWarning("Delete: event {EventId} cannot be deleted (status={Status}).", id, ev.Status);
            return ApiBadRequest("event_not_deletable", "Only events with status 'Waiting' can be deleted.");
        }

        // Refund any completed EventPass purchase for this event before removing it
        var purchase = await db.EventPurchaseSet
            .Where(p => p.EventId == id && (p.Status == PurchaseStatus.Completed || p.Status == PurchaseStatus.Used))
            .FirstOrDefaultAsync(ct);

        var refunded = false;
        if (purchase is not null && !string.IsNullOrEmpty(purchase.StripePaymentIntentId))
        {
            var opts = stripeOpts.Value;
            if (string.IsNullOrEmpty(opts.SecretKey))
            {
                logger.LogError("Delete: cannot refund purchase {PurchaseId} for event {EventId} — Stripe is not configured.", purchase.Id, id);
                return ApiBadRequest("refund_failed", "Could not process the refund. Please try again later.");
            }

            StripeConfiguration.ApiKey = opts.SecretKey;
            try
            {
                var refund = await new RefundService().CreateAsync(new RefundCreateOptions
                {
                    PaymentIntent = purchase.StripePaymentIntentId,
                }, cancellationToken: ct);
                purchase.Refund(refund.Id);
                refunded = true;
                logger.LogInformation("Delete: refunded purchase {PurchaseId} ({PaymentIntent}) for event {EventId}.",
                    purchase.Id, purchase.StripePaymentIntentId, id);
            }
            catch (StripeException ex)
            {
                logger.LogError(ex, "Delete: Stripe refund failed for purchase {PurchaseId}, event {EventId}.", purchase.Id, id);
                return ApiBadRequest("refund_failed", "Could not process the refund. Please try again later.");
            }
        }

        var eventName = ev.Name;
        db.EventSet.Remove(ev);

        var stats = await db.UserStatsSet.FirstOrDefaultAsync(s => s.UserId == ctx.Id.Value, ct);
        stats?.OnEventRemoved(time.GetUtcNow());

        await db.SaveChangesAsync(ct);

        // No uploaded files — safe to remove any leftover R2 folder for this event
        _ = storage.DeleteFolderAsync(id, CancellationToken.None);

        if (refunded)
        {
            var user = await db.UserSet
                .Where(u => u.Id == ctx.Id.Value)
                .Select(u => new { u.EmailAddress, u.FirstName, u.LangCode })
                .FirstOrDefaultAsync(CancellationToken.None);

            if (user is not null)
                await emailService.SendEventDeletedRefundAsync(
                    user.EmailAddress, user.FirstName, eventName, user.LangCode, CancellationToken.None);
        }

        logger.LogInformation("Event {EventId} deleted by user {UserId}.", id, ctx.Id!.Value);
        return TypedResults.NoContent();
    }

    // ── POST /api/events/{id}/cancel ──────────────────────────────────────────
    private static async Task<Results<Ok<ApiResponse<EventListItem>>, NotFound<ApiResponse<object?>>, BadRequest<ApiResponse<object?>>>> Cancel(
        Guid id,
        AppDbContext db, ICurrentUserService currentUser, ILoggerFactory loggerFactory, CancellationToken ct)
    {
        var logger = loggerFactory.CreateLogger("Events");
        var ctx    = await currentUser.ResolveAsync(ct);
        var ev = await db.EventSet
            .FirstOrDefaultAsync(e => e.Id == id && e.UserId == ctx.Id!.Value, ct);

        if (ev is null)
        {
            logger.LogWarning("Cancel: event {EventId} not found for user {UserId}.", id, ctx.Id!.Value);
            return ApiNotFound("event_not_found", "Event not found.");
        }

        if (!ev.CanBeCancelled)
        {
            logger.LogWarning("Cancel: event {EventId} cannot be cancelled (status={Status}).", id, ev.Status);
            return ApiBadRequest("event_not_cancellable", "This event cannot be cancelled.");
        }

        var hasFiles = await db.StreamCircleItemSet.AnyAsync(s => s.EventId == id, ct);
        if (hasFiles)
        {
            logger.LogWarning("Cancel: event {EventId} has files — must be archived instead.", id);
            return ApiBadRequest("event_has_files_use_archive", "Event has uploaded files. Use archive instead of cancel.");
        }

        ev.Cancel();
        await db.SaveChangesAsync(ct);

        var fileCount = await db.StreamCircleItemSet.CountAsync(s => s.EventId == id, ct);
        var isPaid    = await db.ShortUrlSet.AnyAsync(s => s.EventId == id, ct);

        logger.LogInformation("Event {EventId} cancelled by user {UserId}.", id, ctx.Id!.Value);
        return ApiOk(ToListItem(ev, fileCount, isPaid));
    }

    // ── POST /api/events/{id}/archive ────────────────────────────────────────
    private static async Task<Results<Ok<ApiResponse<EventListItem>>, NotFound<ApiResponse<object?>>, BadRequest<ApiResponse<object?>>>> Archive(
        Guid id,
        AppDbContext db, ICurrentUserService currentUser, ILoggerFactory loggerFactory, CancellationToken ct)
    {
        var logger = loggerFactory.CreateLogger("Events");
        var ctx    = await currentUser.ResolveAsync(ct);
        var ev = await db.EventSet
            .FirstOrDefaultAsync(e => e.Id == id && e.UserId == ctx.Id!.Value, ct);
        if (ev is null) return ApiNotFound("event_not_found", "Event not found.");

        if (!ev.CanBeArchived)
        {
            logger.LogWarning("Archive: event {EventId} cannot be archived (status={Status}).", id, ev.Status);
            return ApiBadRequest("event_not_archivable", "This event cannot be archived.");
        }

        ev.Archive();

        // Revoke all active share tokens — archived events should not be publicly accessible
        await db.EventShareSet
            .Where(s => s.EventId == id && s.IsActive)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.IsActive, false), CancellationToken.None);

        await db.SaveChangesAsync(ct);

        var fileCount = await db.StreamCircleItemSet.CountAsync(s => s.EventId == id, ct);
        var isPaid    = await db.ShortUrlSet.AnyAsync(s => s.EventId == id, ct);

        logger.LogInformation("Event {EventId} archived by user {UserId}.", id, ctx.Id!.Value);
        return ApiOk(ToListItem(ev, fileCount, isPaid));
    }

    // ── GET /api/events/{id}/stats ────────────────────────────────────────────
    private static async Task<Results<Ok<ApiResponse<EventFileStats>>, NotFound<ApiResponse<object?>>>> GetStats(
        Guid id,
        AppDbContext db, ICurrentUserService currentUser,
        ILoggerFactory loggerFactory,
        CancellationToken ct)
    {
        var logger = loggerFactory.CreateLogger("Events");
        var ctx    = await currentUser.ResolveAsync(ct);
        var belongs = await db.EventSet.AnyAsync(e => e.Id == id && e.UserId == ctx.Id!.Value, ct);
        if (!belongs) return ApiNotFound("event_not_found", "Event not found.");

        var agg = await db.StreamCircleItemSet
            .Where(s => s.EventId == id)
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Total     = g.Count(),
                Images    = g.Count(s => s.StreamType == StreamType.Image),
                Videos    = g.Count(s => s.StreamType == StreamType.Video),
                Size      = g.Sum(s => s.FileSizeBytes),
                Downloads = g.Sum(s => (long)s.DownloadCount),
            })
            .FirstOrDefaultAsync(ct);

        var qrScans = await db.ShortUrlSet
            .Where(s => s.EventId == id)
            .Select(s => s.VisitedCount)
            .FirstOrDefaultAsync(ct);

        return ApiOk(new EventFileStats(
            TotalFiles:     agg?.Total     ?? 0,
            TotalImages:    agg?.Images    ?? 0,
            TotalVideos:    agg?.Videos    ?? 0,
            TotalSizeBytes: agg?.Size      ?? 0,
            TotalDownloads: agg?.Downloads ?? 0,
            QrScanCount:    qrScans));
    }

    // ── GET /api/events/{id}/analytics ───────────────────────────────────────
    private static async Task<Results<Ok<ApiResponse<EventAnalyticsResponse>>, NotFound<ApiResponse<object?>>>> GetAnalytics(
        Guid id,
        AppDbContext db, 
        ICurrentUserService currentUser, 
        ILoggerFactory loggerFactory, 
        TimeProvider time, 
        CancellationToken ct)
    {
        var logger  = loggerFactory.CreateLogger("Events");
        var ctx     = await currentUser.ResolveAsync(ct);
        var belongs = await db.EventSet.AnyAsync(e => e.Id == id && e.UserId == ctx.Id!.Value, ct);
        if (!belongs) return ApiNotFound("event_not_found", "Event not found.");

        var items = await db.StreamCircleItemSet
            .AsNoTracking()
            .Where(s => s.EventId == id)
            .Select(s => new { s.StreamType, s.FileSizeBytes, s.DownloadCount, s.CreatedAt })
            .ToListAsync(ct);

        var qrScans = await db.ShortUrlSet
            .Where(s => s.EventId == id)
            .Select(s => s.VisitedCount)
            .FirstOrDefaultAsync(ct);

        var cutoff = time.GetUtcNow().UtcDateTime.Date.AddDays(-13);
        var daily  = items
            .Where(s => s.CreatedAt.Date >= cutoff)
            .GroupBy(s => DateOnly.FromDateTime(s.CreatedAt.Date))
            .Select(g => new DailyUploadCount(
                g.Key,
                g.Count(s => s.StreamType == StreamType.Image),
                g.Count(s => s.StreamType == StreamType.Video)))
            .OrderBy(d => d.Date)
            .ToList();

        // Fill in zero-count days so the chart has a continuous line
        var allDays = Enumerable.Range(0, 14)
            .Select(i => DateOnly.FromDateTime(cutoff.AddDays(i)))
            .Select(d => daily.FirstOrDefault(x => x.Date == d) ?? new DailyUploadCount(d, 0, 0))
            .ToList();

        return ApiOk(new EventAnalyticsResponse(
            TotalFiles:         items.Count,
            TotalImages:        items.Count(s => s.StreamType == StreamType.Image),
            TotalVideos:        items.Count(s => s.StreamType == StreamType.Video),
            TotalSizeBytes:     items.Sum(s => s.FileSizeBytes),
            TotalDownloads:     items.Sum(s => (long)s.DownloadCount),
            QrScanCount:        qrScans,
            DailyUploads:       allDays,
            AvgFileSizeBytes:   items.Count > 0 ? (long)items.Average(s => s.FileSizeBytes) : 0,
            LargestFileSizeBytes: items.Count > 0 ? items.Max(s => s.FileSizeBytes) : 0));
    }

    // ── GET /api/events/{id}/qr.png[?color=004ac6] ───────────────────────────
    private static async Task<Results<FileContentHttpResult, NotFound<ApiResponse<object?>>>> GetQrPng(
        Guid id,
        string? color,
        AppDbContext db, 
        ICurrentUserService currentUser,
        IQrCodeGeneratorService qrService, ILoggerFactory loggerFactory, CancellationToken ct)
    {
        var logger   = loggerFactory.CreateLogger("Events");
        var ctx      = await currentUser.ResolveAsync(ct);
        var shortUrl = await db.ShortUrlSet
            .AsNoTracking()
            .Include(s => s.Event)
            .FirstOrDefaultAsync(s => s.EventId == id && s.Event!.UserId == ctx.Id!.Value, ct);

        if (shortUrl is null)
        {
            logger.LogWarning("GetQrPng: ShortUrl not found for event {EventId}.", id);
            return ApiNotFound("short_url_not_found", "QR code not available for this event.");
        }

        var base64 = qrService.GenerateQrCode(shortUrl.GeneratedUrl.ToString(), darkHex: color);
        var bytes  = Convert.FromBase64String(base64);

        logger.LogInformation("GetQrPng: QR PNG ({Bytes} bytes, color={Color}) served for event {EventId}.",
            bytes.Length, color ?? "default", id);
        return TypedResults.File(bytes, "image/png", $"qr-{id}.png");
    }

    // ── POST /api/events/{id}/cover ───────────────────────────────────────────
    private static async Task<IResult> UploadCover(
        Guid id,
        HttpContext httpCtx,
        AppDbContext db,
        ICurrentUserService currentUser,
        IThumbnailService thumbs,
        ILoggerFactory loggerFactory,
        CancellationToken ct)
    {
        var logger = loggerFactory.CreateLogger("Events");
        var ctx    = await currentUser.ResolveAsync(ct);
        var ev = await db.EventSet
            .FirstOrDefaultAsync(e => e.Id == id && e.UserId == ctx.Id!.Value, ct);
        if (ev is null) return ApiNotFound("event_not_found", "Event not found.");

        if (!httpCtx.Request.HasFormContentType) return ApiBadRequest("multipart_expected", "Expected a multipart/form-data request.");
        var form = await httpCtx.Request.ReadFormAsync(ct);
        var file = form.Files.GetFile("file");
        if (file is null) return ApiBadRequest("no_file", "No file was provided.");

        var mime = file.ContentType.Split(';')[0].Trim().ToLowerInvariant();

        await using var srcStream = file.OpenReadStream();
        var raw = new MemoryStream();
        await srcStream.CopyToAsync(raw, ct);

        // Store a thumbnail-sized version in the DB to keep row size small
        var thumbnail = await thumbs.GenerateAsync(new MemoryStream(raw.ToArray()), mime, ct);
        byte[] coverBytes;
        if (thumbnail is not null)
        {
            await using (thumbnail)
                coverBytes = thumbnail.ToArray();
        }
        else
        {
            coverBytes = raw.ToArray();
        }

        ev.SetCover(coverBytes, "image/jpeg");
        await db.SaveChangesAsync(CancellationToken.None);

        logger.LogInformation("Cover photo stored in DB for event {EventId}.", id);
        return TypedResults.NoContent();
    }

    // ── GET /api/events/{id}/cover-image ─────────────────────────────────────
    private static async Task<IResult> ServeCoverImage(
        Guid id,
        AppDbContext db,
        CancellationToken ct)
    {
        var ev = await db.EventSet.AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == id, ct);

        if (ev?.CoverImageData is null)
            return ApiNotFound("cover_image_not_found", "Cover image not found.");

        return TypedResults.Bytes(ev.CoverImageData, ev.CoverContentType ?? "image/jpeg");
    }

    // ── GET /api/events/{id}/public (anonymous) ───────────────────────────────
    private static async Task<IResult> GetPublic(
        Guid id, AppDbContext db, CancellationToken ct)
    {
        var ev = await db.EventSet.AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == id, ct);
        if (ev is null) return ApiNotFound("event_not_found", "Event not found.");

        // Embed cover as base64 data URL — avoids cross-port browser URL resolution issues
        string? coverUrl = null;
        if (ev.CoverImageData is not null)
            coverUrl = $"data:{ev.CoverContentType ?? "image/jpeg"};base64,{Convert.ToBase64String(ev.CoverImageData)}";

        var creatorLang = await db.UserSet.AsNoTracking()
            .Where(u => u.Id == ev.UserId)
            .Select(u => u.LangCode)
            .FirstOrDefaultAsync(ct) ?? "en";

        var isPaid = await db.ShortUrlSet.AnyAsync(s => s.EventId == id, ct);

        var isAcceptingUploads = isPaid
            && ev.Status is not (EventStatus.Archived or EventStatus.Cancelled or EventStatus.Completed);
        return ApiOk(new EventPublicInfo(
            ev.Id, ev.Name, ev.EventHeader, ev.DateTime, ev.Address,
            coverUrl is null ? null : new Uri(coverUrl),
            creatorLang, isAcceptingUploads, isPaid));
    }
    private static async Task<IResult> GenerateAiCover(
        Guid id,
        AppDbContext db,
        ICurrentUserService currentUser,
        IOllamaCoverService coverService,
        ILoggerFactory loggerFactory,
        CancellationToken ct)
    {
        var logger = loggerFactory.CreateLogger("Events");
        var ctx    = await currentUser.ResolveAsync(ct);

        var ev = await db.EventSet.AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == id && e.UserId == ctx.Id!.Value, ct);
        if (ev is null) return ApiNotFound("event_not_found", "Event not found.");

        logger.LogInformation("AI cover options requested for event {EventId} by user {UserId}.", id, ctx.Id!.Value);

        var (cacheKey, options) = await coverService.GenerateOptionsAsync(ev, ct);
        return ApiOk(new AiCoverOptionsResponse(cacheKey.ToString(), options));
    }

    // ── POST /api/events/{id}/ai-cover/apply ─────────────────────────────────
    private static async Task<IResult> ApplyAiCover(
        Guid id,
        ApplyCoverRequest request,
        AppDbContext db,
        ICurrentUserService currentUser,
        IOllamaCoverService coverService,
        ILoggerFactory loggerFactory,
        CancellationToken ct)
    {
        var logger = loggerFactory.CreateLogger("Events");
        var ctx    = await currentUser.ResolveAsync(ct);

        var ev = await db.EventSet
            .FirstOrDefaultAsync(e => e.Id == id && e.UserId == ctx.Id!.Value, ct);
        if (ev is null) return ApiNotFound("event_not_found", "Event not found.");

        var coverBytes = coverService.GetCachedOption(request.CacheKey, request.Index);
        if (coverBytes is null)
            return ApiBadRequest("cover_option_expired", "Cover option expired or index out of range. Please regenerate.");

        ev.SetCover(coverBytes, "image/jpeg");
        await db.SaveChangesAsync(ct);

        logger.LogInformation(
            "AI cover option {Index} applied to event {EventId} ({Bytes} bytes).",
            request.Index, id, coverBytes.Length);
        return TypedResults.NoContent();
    }

    // ── POST /api/events/{id}/share-email ────────────────────────────────────
    private static async Task<IResult> ShareEmail(
        Guid id,
        ShareEventEmailRequest request,
        AppDbContext db,
        ICurrentUserService currentUser,
        IEmailService emailService,
        ILoggerFactory loggerFactory,
        CancellationToken ct)
    {
        var logger = loggerFactory.CreateLogger("Events");

        if (string.IsNullOrWhiteSpace(request.RecipientEmail))
            return ApiBadRequest("recipient_email_required", "Recipient email is required.");

        var ctx = await currentUser.ResolveAsync(ct);
        var ev = await db.EventSet.AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == id && e.UserId == ctx.Id!.Value, ct);
        if (ev is null)
            return ApiNotFound("event_not_found", "Event not found.");

        var shortUrlUri = await db.ShortUrlSet.AsNoTracking()
            .Where(s => s.EventId == id)
            .Select(s => s.GeneratedUrl)
            .FirstOrDefaultAsync(ct);

        if (shortUrlUri is null)
            return ApiBadRequest("short_url_not_found", "Short URL not found for this event.");

        var langCode = await db.UserSet.AsNoTracking()
            .Where(u => u.Id == ctx.Id.Value)
            .Select(u => u.LangCode)
            .FirstOrDefaultAsync(ct) ?? "en";

        await emailService.SendEventShareLinkAsync(
            request.RecipientEmail, ev.Name, ev.EventHeader, shortUrlUri.ToString(), langCode, ct);

        logger.LogInformation("Event share email queued for event {EventId} to {Email}.", id, request.RecipientEmail.MaskEmail());
        return TypedResults.NoContent();
    }

    // ── GET /api/events/{id}/poster (anonymous) ───────────────────────────────
    private static async Task<IResult> GetPoster(
        Guid id,
        AppDbContext db,
        CancellationToken ct)
    {
        var ev = await db.EventSet.AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == id, ct);
        if (ev is null) return ApiNotFound("event_not_found", "Event not found.");

        var shortUrl = await db.ShortUrlSet.AsNoTracking()
            .FirstOrDefaultAsync(s => s.EventId == id, ct);

        var contentUrl = shortUrl?.GeneratedUrl?.ToString();
        var poster = EventPosterRenderer.Render(ev, contentUrl);
        return TypedResults.File(poster, "image/png", $"poster-{id}.png");
    }

    // ── Helpers ───────────────────────────────────────────────────────────────
    private static EventListItem ToListItem(Domain.Events.Event ev, int fileCount, bool isPaid) => new(
        Id:             ev.Id,
        Name:           ev.Name,
        EventHeader:    ev.EventHeader,
        DateTime:       ev.DateTime,
        Address:        ev.Address,
        Description:    ev.Description,
        Occasion:       ev.Occasion,
        Status:         ev.Status.ToString(),
        FileCount:      fileCount,
        CanBeDeleted:   ev.CanBeDeleted,
        CanBeEdited:    ev.CanBeEdited,
        CanBeCancelled: ev.CanBeCancelled,
        CanBeArchived:  ev.CanBeArchived,
        HasCover:       ev.CoverImageData is not null,
        IsPaid:         isPaid);

    private static EventResponse ToResponse(StreamCircle.App.Domain.Events.Event ev, int fileCount, string? qrBase64, string? contentUrl, string? coverBase64) => new(
        Id:               ev.Id,
        Name:             ev.Name,
        EventHeader:      ev.EventHeader,
        DateTime:         ev.DateTime,
        Address:          ev.Address,
        Description:      ev.Description,
        Occasion:         ev.Occasion,
        Status:           ev.Status.ToString(),
        FileCount:        fileCount,
        QrCodeBase64:     qrBase64 != null ? new Uri(qrBase64) : null,
        ContentUrl:       contentUrl != null ? new Uri(contentUrl) : null,
        CoverImageBase64: coverBase64,
        CanBeDeleted:     ev.CanBeDeleted,
        CanBeEdited:      ev.CanBeEdited,
        CanBeCancelled:   ev.CanBeCancelled,
        CanBeArchived:    ev.CanBeArchived);
}
