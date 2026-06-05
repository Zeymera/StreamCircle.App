using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using StreamCircle.App.Contracts.Events.Requests;
using StreamCircle.App.Contracts.Events.Responses;
using StreamCircle.App.Contracts.Files;
using StreamCircle.App.Domain.Enums;
using StreamCircle.App.Domain.Events;
using StreamCircle.App.Domain.Users;
using StreamCircle.App.Infrastructure;
using StreamCircle.App.WebApi.Filters;
using StreamCircle.App.WebApi.Services.Abstractions;

namespace StreamCircle.App.WebApi.EndPoints.Events;

internal static class EventEndpointBuilder
{
    public static void MapEventEndPoints(this IEndpointRouteBuilder app)
    {
        var events = app.MapGroup("/api/events").RequireAuthorization();

        events.MapGet("/", GetAll)
            .WithName("GetEvents")
            .Produces<IReadOnlyList<EventListItem>>();

        events.MapPost("/", Create)
            .WithName("CreateEvent")
            .AddEndpointFilter<ValidationFilter<CreateEventRequest>>()
            .Produces<EventListItem>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status402PaymentRequired);

        events.MapGet("/{id:guid}", GetById)
            .WithName("GetEventById")
            .Produces<EventResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        events.MapPut("/{id:guid}", Update)
            .WithName("UpdateEvent")
            .AddEndpointFilter<ValidationFilter<UpdateEventRequest>>()
            .Produces<EventListItem>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);

        events.MapDelete("/{id:guid}", Delete)
            .WithName("DeleteEvent")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);

        events.MapGet("/{id:guid}/stats", GetStats)
            .WithName("GetEventStats")
            .Produces<EventFileStats>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        events.MapGet("/{id:guid}/analytics", GetAnalytics)
            .WithName("GetEventAnalytics")
            .Produces<EventAnalyticsResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        events.MapPost("/{id:guid}/cancel", Cancel)
            .WithName("CancelEvent")
            .Produces<EventListItem>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);

        events.MapPost("/{id:guid}/archive", Archive)
            .WithName("ArchiveEvent")
            .Produces<EventListItem>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);

        events.MapGet("/{id:guid}/qr.png", GetQrPng)
            .WithName("GetEventQrPng")
            .Produces<byte[]>(contentType: "image/png")
            .ProducesProblem(StatusCodes.Status404NotFound);

        events.MapPost("/{id:guid}/cover", UploadCover)
            .WithName("UploadEventCover")
            .DisableAntiforgery()
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);

        events.MapPost("/{id:guid}/ai-cover", GenerateAiCover)
            .WithName("GenerateEventAiCover")
            .Produces<AiCoverOptionsResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        events.MapPost("/{id:guid}/ai-cover/apply", ApplyAiCover)
            .WithName("ApplyEventAiCover")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);

        events.MapPost("/{id:guid}/share-email", ShareEmail)
            .WithName("ShareEventEmail")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);

        // Serve cover image from DB — anonymous
        app.MapGet("/api/events/{id:guid}/cover-image", ServeCoverImage)
            .WithName("ServeEventCoverImage")
            .AllowAnonymous();

        // Anonymous — used by the guest upload page to display event name and cover image
        app.MapGet("/api/events/{id:guid}/public", GetPublic)
            .WithName("GetEventPublic")
            .Produces<EventPublicInfo>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .AllowAnonymous();


        events.MapPost("/{id:guid}/ai-cover-anonymous", GenerateAiCover2)
           .WithName("GenerateEventAiCoverAnonymous")
           .Produces<AiCoverOptionsResponse>()
           .ProducesProblem(StatusCodes.Status404NotFound)
           .AllowAnonymous();
    }

    // ── GET /api/events ───────────────────────────────────────────────────────
    private static async Task<Ok<IReadOnlyList<EventListItem>>> GetAll(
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
                FileCount = db.StreamCircleItemSet.Count(s => s.EventId == e.Id)
            })
            .ToListAsync(ct);

        var result = items.Select(x => ToListItem(x.Event, x.FileCount)).ToList();

        logger.LogDebug("GetAll: returned {Count} events for user {UserId}.", result.Count, ctx.Id.Value);
        return TypedResults.Ok<IReadOnlyList<EventListItem>>(result);
    }

    // ── POST /api/events ──────────────────────────────────────────────────────
    private static async Task<IResult> Create(
        CreateEventRequest request,
        AppDbContext db,
        ICurrentUserService currentUser,
        IUrlShorterService urlShorter,
        HttpContext httpContext,
        IFileStorageService storage,
        TimeProvider time,
        ILoggerFactory loggerFactory,
        CancellationToken ct)
    {
        var logger = loggerFactory.CreateLogger("Events");
        var ctx = await currentUser.ResolveAsync(ct);        
        // ── Validate purchase ─────────────────────────────────────────────
        int fileLimit = 0;
        EventPurchase? purchase = null;

        if (request.PurchaseId.HasValue)
        {
            purchase = await db.EventPurchaseSet
                .FirstOrDefaultAsync(p => p.Id == request.PurchaseId.Value
                                       && p.UserId == ctx.Id.Value, ct);

            if (purchase is null)
            {
                logger.LogWarning("Create: purchase {PurchaseId} not found for user {UserId}.", request.PurchaseId, ctx.Id.Value);
                return TypedResults.BadRequest("Purchase not found.");
            }

            if (!purchase.IsAvailable)
            {
                logger.LogWarning("Create: purchase {PurchaseId} is not available (status={Status}).", purchase.Id, purchase.Status);
                return TypedResults.BadRequest($"Purchase is not available (status: {purchase.Status}).");
            }

            fileLimit = purchase.Plan.GetFileLimit();
        }

        var ev = Event.Create(ctx.Id.Value, request.Name, request.EventHeader,
            request.DateTime.ToUniversalTime(), request.Address, request.Description,
            request.Occasion, fileLimit);

        var req         = httpContext.Request;
        var originalUrl = new Uri($"{req.Scheme}://{req.Host}/upload/{ev.Id}");
        var generatedUrl = await urlShorter.ShortenUrlAsync(ev.Id);
        var shortUrl    = ShortUrl.Create(ev.Id, originalUrl, generatedUrl);

        db.EventSet.Add(ev);
        db.ShortUrlSet.Add(shortUrl);

        if (purchase is not null)
        {
            purchase.LinkEvent(ev.Id);
            logger.LogInformation("Purchase {PurchaseId} (plan={Plan}) linked to event {EventId}.",
                purchase.Id, purchase.Plan, ev.Id);
        }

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

        logger.LogInformation("Event {EventId} created by user {UserId}. Plan={Plan} FileLimit={FileLimit} ShortUrl={ShortUrl}.",
            ev.Id, ctx.Id.Value, purchase?.Plan.ToString() ?? "none", fileLimit, generatedUrl);

        return TypedResults.Created($"/api/events/{ev.Id}", ToListItem(ev, 0));
    }

    // ── GET /api/events/{id} ──────────────────────────────────────────────────
    private static async Task<Results<Ok<EventResponse>, NotFound>> GetById(
        Guid id,
        AppDbContext db, ICurrentUserService currentUser,
        IQrCodeGeneratorService qrService, ILoggerFactory loggerFactory, CancellationToken ct)
    {
        var logger = loggerFactory.CreateLogger("Events");
        var ctx    = await currentUser.ResolveAsync(ct);
        if (ctx.Id.IsEmpty)
        {
            logger.LogWarning("GetById: anonymous user cannot access event {EventId}.", id);
            return TypedResults.NotFound();
        }

        var ev = await db.EventSet
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == id && e.UserId == ctx.Id!.Value, ct);

        if (ev is null)
        {
            logger.LogWarning("GetById: event {EventId} not found for user {UserId}.", id, ctx.Id!.Value);
            return TypedResults.NotFound();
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
        return TypedResults.Ok(ToResponse(ev, fileCount, qrBase64, contentUrl, coverBase64));
    }

    // ── PUT /api/events/{id} ──────────────────────────────────────────────────
    private static async Task<Results<Ok<EventListItem>, NotFound, BadRequest<string>>> Update(
        Guid id,
        UpdateEventRequest request,
        AppDbContext db, ICurrentUserService currentUser, ILoggerFactory loggerFactory, CancellationToken ct)
    {
        var logger = loggerFactory.CreateLogger("Events");
        var ctx    = await currentUser.ResolveAsync(ct);
        if (ctx.Id.IsEmpty)
        {
            logger.LogWarning("Update: anonymous user cannot update event {EventId}.", id);
            return TypedResults.NotFound();
        }
        var ev = await db.EventSet
            .FirstOrDefaultAsync(e => e.Id == id && e.UserId == ctx.Id!.Value, ct);

        if (ev is null)
        {
            logger.LogWarning("Update: event {EventId} not found for user {UserId}.", id, ctx.Id!.Value);
            return TypedResults.NotFound();
        }

        if (!ev.CanBeEdited)
        {
            logger.LogWarning("Update: event {EventId} cannot be edited (status={Status}).", id, ev.Status);
            return TypedResults.BadRequest("This event can no longer be edited.");
        }

        ev.Update(request.Name, request.EventHeader, request.DateTime, request.Address, request.Description, request.Occasion);
        await db.SaveChangesAsync(ct);

        var fileCount = await db.StreamCircleItemSet.CountAsync(s => s.EventId == id, ct);

        logger.LogInformation("Event {EventId} updated by user {UserId}.", id, ctx.Id!.Value);
        return TypedResults.Ok(ToListItem(ev, fileCount));
    }

    // ── DELETE /api/events/{id} ───────────────────────────────────────────────
    private static async Task<Results<NoContent, NotFound, BadRequest<string>>> Delete(
        Guid id,
        AppDbContext db, ICurrentUserService currentUser,
        IFileStorageService storage,
        TimeProvider time,
        ILoggerFactory loggerFactory, CancellationToken ct)
    {
        var logger = loggerFactory.CreateLogger("Events");
        var ctx    = await currentUser.ResolveAsync(ct);
        if (ctx.Id.IsEmpty)
        {
            logger.LogWarning("Delete: anonymous user cannot delete event {EventId}.", id);
            return TypedResults.NotFound();
        }
        var ev = await db.EventSet
            .FirstOrDefaultAsync(e => e.Id == id && e.UserId == ctx.Id!.Value, ct);

        if (ev is null)
        {
            logger.LogWarning("Delete: event {EventId} not found for user {UserId}.", id, ctx.Id!.Value);
            return TypedResults.NotFound();
        }

        if (!ev.CanBeDeleted)
        {
            logger.LogWarning("Delete: event {EventId} cannot be deleted (status={Status}).", id, ev.Status);
            return TypedResults.BadRequest("Only events with status 'Waiting' can be deleted.");
        }

        db.EventSet.Remove(ev);

        var stats = await db.UserStatsSet.FirstOrDefaultAsync(s => s.UserId == ctx.Id.Value, ct);
        stats?.OnEventRemoved(time.GetUtcNow());

        await db.SaveChangesAsync(ct);

        // Use DB as source of truth — if no StreamCircleItems exist, clean up R2 folder
        var hasFiles = await db.StreamCircleItemSet.AnyAsync(s => s.EventId == id, ct);
        if (!hasFiles)
            _ = storage.DeleteFolderAsync(id, CancellationToken.None);

        logger.LogInformation("Event {EventId} deleted by user {UserId}.", id, ctx.Id!.Value);
        return TypedResults.NoContent();
    }

    // ── POST /api/events/{id}/cancel ──────────────────────────────────────────
    private static async Task<Results<Ok<EventListItem>, NotFound, BadRequest<string>>> Cancel(
        Guid id,
        AppDbContext db, ICurrentUserService currentUser, ILoggerFactory loggerFactory, CancellationToken ct)
    {
        var logger = loggerFactory.CreateLogger("Events");
        var ctx    = await currentUser.ResolveAsync(ct);
        if (ctx.Id.IsEmpty)
        {
            logger.LogWarning("Cancel: anonymous user cannot cancel event {EventId}.", id);
            return TypedResults.NotFound();
        }
        var ev = await db.EventSet
            .FirstOrDefaultAsync(e => e.Id == id && e.UserId == ctx.Id!.Value, ct);

        if (ev is null)
        {
            logger.LogWarning("Cancel: event {EventId} not found for user {UserId}.", id, ctx.Id!.Value);
            return TypedResults.NotFound();
        }

        if (!ev.CanBeCancelled)
        {
            logger.LogWarning("Cancel: event {EventId} cannot be cancelled (status={Status}).", id, ev.Status);
            return TypedResults.BadRequest("This event cannot be cancelled.");
        }

        var hasFiles = await db.StreamCircleItemSet.AnyAsync(s => s.EventId == id, ct);
        if (hasFiles)
        {
            logger.LogWarning("Cancel: event {EventId} has files — must be archived instead.", id);
            return TypedResults.BadRequest("Event has uploaded files. Use archive instead of cancel.");
        }

        ev.Cancel();
        await db.SaveChangesAsync(ct);

        var fileCount = await db.StreamCircleItemSet.CountAsync(s => s.EventId == id, ct);

        logger.LogInformation("Event {EventId} cancelled by user {UserId}.", id, ctx.Id!.Value);
        return TypedResults.Ok(ToListItem(ev, fileCount));
    }

    // ── POST /api/events/{id}/archive ────────────────────────────────────────
    private static async Task<Results<Ok<EventListItem>, NotFound, BadRequest<string>>> Archive(
        Guid id,
        AppDbContext db, ICurrentUserService currentUser, ILoggerFactory loggerFactory, CancellationToken ct)
    {
        var logger = loggerFactory.CreateLogger("Events");
        var ctx    = await currentUser.ResolveAsync(ct);
        if (ctx.Id.IsEmpty)
        {
            logger.LogWarning("Archive: anonymous user cannot archive event {EventId}.", id);
            return TypedResults.NotFound();
        } 
        var ev = await db.EventSet
            .FirstOrDefaultAsync(e => e.Id == id && e.UserId == ctx.Id!.Value, ct);
        if (ev is null) return TypedResults.NotFound();

        if (!ev.CanBeArchived)
        {
            logger.LogWarning("Archive: event {EventId} cannot be archived (status={Status}).", id, ev.Status);
            return TypedResults.BadRequest("This event cannot be archived.");
        }

        ev.Archive();

        // Revoke all active share tokens — archived events should not be publicly accessible
        await db.EventShareSet
            .Where(s => s.EventId == id && s.IsActive)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.IsActive, false), CancellationToken.None);

        await db.SaveChangesAsync(ct);

        var fileCount = await db.StreamCircleItemSet.CountAsync(s => s.EventId == id, ct);

        logger.LogInformation("Event {EventId} archived by user {UserId}.", id, ctx.Id!.Value);
        return TypedResults.Ok(ToListItem(ev, fileCount));
    }

    // ── GET /api/events/{id}/stats ────────────────────────────────────────────
    private static async Task<Results<Ok<EventFileStats>, NotFound>> GetStats(
        Guid id,
        AppDbContext db, ICurrentUserService currentUser,
        ILoggerFactory loggerFactory,
        CancellationToken ct)
    {
        var logger = loggerFactory.CreateLogger("Events");
        var ctx = await currentUser.ResolveAsync(ct);
        if (ctx.Id.IsEmpty)
        {
            logger.LogWarning("Archive: anonymous user cannot archive event {EventId}.", id);
            return TypedResults.NotFound();
        }
        var belongs = await db.EventSet.AnyAsync(e => e.Id == id && e.UserId == ctx.Id!.Value, ct);
        if (!belongs) return TypedResults.NotFound();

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

        return TypedResults.Ok(new EventFileStats(
            TotalFiles:     agg?.Total     ?? 0,
            TotalImages:    agg?.Images    ?? 0,
            TotalVideos:    agg?.Videos    ?? 0,
            TotalSizeBytes: agg?.Size      ?? 0,
            TotalDownloads: agg?.Downloads ?? 0,
            QrScanCount:    qrScans));
    }

    // ── GET /api/events/{id}/analytics ───────────────────────────────────────
    private static async Task<Results<Ok<EventAnalyticsResponse>, NotFound>> GetAnalytics(
        Guid id,
        AppDbContext db, 
        ICurrentUserService currentUser, 
        ILoggerFactory loggerFactory, 
        TimeProvider time, 
        CancellationToken ct)
    {
        var logger = loggerFactory.CreateLogger("Events");
        var ctx = await currentUser.ResolveAsync(ct);
        if (ctx.Id.IsEmpty)
        {
            logger.LogWarning("GetAnalytics: anonymous user cannot view analytics for event {EventId}.", id);
            return TypedResults.NotFound();
        }
        var belongs = await db.EventSet.AnyAsync(e => e.Id == id && e.UserId == ctx.Id!.Value, ct);
        if (!belongs) return TypedResults.NotFound();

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

        return TypedResults.Ok(new EventAnalyticsResponse(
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
    private static async Task<Results<FileContentHttpResult, NotFound>> GetQrPng(
        Guid id,
        string? color,
        AppDbContext db, 
        ICurrentUserService currentUser,
        IQrCodeGeneratorService qrService, ILoggerFactory loggerFactory, CancellationToken ct)
    {
        var logger = loggerFactory.CreateLogger("Events");
        var ctx    = await currentUser.ResolveAsync(ct);
        if (ctx.Id.IsEmpty)
        {
            logger.LogWarning("GetQrPng: anonymous user cannot view QR code for event {EventId}.", id);
            return TypedResults.NotFound();
        }
        var shortUrl = await db.ShortUrlSet
            .AsNoTracking()
            .Include(s => s.Event)
            .FirstOrDefaultAsync(s => s.EventId == id && s.Event!.UserId == ctx.Id!.Value, ct);

        if (shortUrl is null)
        {
            logger.LogWarning("GetQrPng: ShortUrl not found for event {EventId}.", id);
            return TypedResults.NotFound();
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
        var ctx = await currentUser.ResolveAsync(ct);
        if (ctx.Id.IsEmpty)
        {
            logger.LogWarning("UploadCover: anonymous user cannot upload cover for event {EventId}.", id);
            return TypedResults.NotFound();
        }
        var ev = await db.EventSet
            .FirstOrDefaultAsync(e => e.Id == id && e.UserId == ctx.Id!.Value, ct);
        if (ev is null) return TypedResults.NotFound();

        if (!httpCtx.Request.HasFormContentType) return TypedResults.BadRequest("Multipart expected.");
        var form = await httpCtx.Request.ReadFormAsync(ct);
        var file = form.Files.GetFile("file");
        if (file is null) return TypedResults.BadRequest("No file.");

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
            return TypedResults.NotFound();

        return TypedResults.Bytes(ev.CoverImageData, ev.CoverContentType ?? "image/jpeg");
    }

    // ── GET /api/events/{id}/public (anonymous) ───────────────────────────────
    private static async Task<IResult> GetPublic(
        Guid id, AppDbContext db, CancellationToken ct)
    {
        var ev = await db.EventSet.AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == id, ct);
        if (ev is null) return TypedResults.NotFound();

        // Embed cover as base64 data URL — avoids cross-port browser URL resolution issues
        string? coverUrl = null;
        if (ev.CoverImageData is not null)
            coverUrl = $"data:{ev.CoverContentType ?? "image/jpeg"};base64,{Convert.ToBase64String(ev.CoverImageData)}";

        var creatorLang = await db.UserSet.AsNoTracking()
            .Where(u => u.Id == ev.UserId)
            .Select(u => u.LangCode)
            .FirstOrDefaultAsync(ct) ?? "en";

        var isAcceptingUploads = ev.Status is not (EventStatus.Archived or EventStatus.Cancelled or EventStatus.Completed);
        return TypedResults.Ok(new EventPublicInfo(
            ev.Id, ev.Name, ev.EventHeader, ev.DateTime, ev.Address,
            coverUrl is null ? null : new Uri(coverUrl),
            creatorLang, isAcceptingUploads));
    }

    // ── POST /api/events/{id}/ai-cover ───────────────────────────────────────

    private static async Task<IResult> GenerateAiCover2(
        Guid id,
        IOllamaCoverService coverService,
        ILoggerFactory loggerFactory,
        CancellationToken ct)
    {
        var (cacheKey, options) = await coverService.GenerateOptionsAsync(Event.Create(1, "2026 Yaz Merhaba Partisi", "2026 Yaza Merhaba",
            DateTime.Now.AddDays(20), null, "Uzun güzel bir yaz partisi olacak. Plajda, güneşin altında, bol müzikli ve eğlenceli bir gün geçireceğiz. Herkes davetli!", EventOccasion.Corporate)
            ,ct);
        return TypedResults.Ok(new AiCoverOptionsResponse(cacheKey.ToString(), options));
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
        if (ev is null) return TypedResults.NotFound();

        logger.LogInformation("AI cover options requested for event {EventId} by user {UserId}.", id, ctx.Id!.Value);

        var (cacheKey, options) = await coverService.GenerateOptionsAsync(ev, ct);
        return TypedResults.Ok(new AiCoverOptionsResponse(cacheKey.ToString(), options));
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
        if (ev is null) return TypedResults.NotFound();

        var coverBytes = coverService.GetCachedOption(request.CacheKey, request.Index);
        if (coverBytes is null)
            return TypedResults.BadRequest("Cover option expired or index out of range. Please regenerate.");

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
            return TypedResults.BadRequest("Recipient email is required.");

        var ctx = await currentUser.ResolveAsync(ct);
        if (ctx.Id.IsEmpty)
        {
            logger.LogWarning("ShareEmail: anonymous user cannot share email for event {EventId}.", id);
            return TypedResults.NotFound();
        }
        var ev = await db.EventSet.AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == id && e.UserId == ctx.Id!.Value, ct);
        if (ev is null)
            return TypedResults.NotFound();

        var shortUrlUri = await db.ShortUrlSet.AsNoTracking()
            .Where(s => s.EventId == id)
            .Select(s => s.GeneratedUrl)
            .FirstOrDefaultAsync(ct);

        if (shortUrlUri is null)
            return TypedResults.BadRequest("Short URL not found for this event.");

        var langCode = await db.UserSet.AsNoTracking()
            .Where(u => u.Id == ctx.Id!.Value)
            .Select(u => u.LangCode)
            .FirstOrDefaultAsync(ct) ?? "en";

        await emailService.SendEventShareLinkAsync(
            request.RecipientEmail, ev.Name, ev.EventHeader, shortUrlUri.ToString(), langCode, ct);

        logger.LogInformation("Event share email queued for event {EventId} to {Email}.", id, MaskEmail(request.RecipientEmail));
        return TypedResults.NoContent();
    }

    private static string MaskEmail(string email)
    {
        var at = email.IndexOf('@', StringComparison.Ordinal);
        return at <= 1 ? "***" : $"{email[0]}***{email[at..]}";
    }

    // ── Helpers ───────────────────────────────────────────────────────────────
    private static EventListItem ToListItem(Event ev, int fileCount) => new(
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
        CanBeArchived:  ev.CanBeArchived);

    private static EventResponse ToResponse(Event ev, int fileCount, string? qrBase64, string? contentUrl, string? coverBase64) => new(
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
