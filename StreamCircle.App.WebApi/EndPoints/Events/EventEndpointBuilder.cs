using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using StreamCircle.App.Contracts.Events.Requests;
using StreamCircle.App.Contracts.Events.Responses;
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
            .ProducesProblem(StatusCodes.Status401Unauthorized);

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

        events.MapPost("/{id:guid}/cancel", Cancel)
            .WithName("CancelEvent")
            .Produces<EventListItem>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);

        events.MapGet("/{id:guid}/qr.png", GetQrPng)
            .WithName("GetEventQrPng")
            .Produces<byte[]>(contentType: "image/png")
            .ProducesProblem(StatusCodes.Status404NotFound);
    }

    // ── GET /api/events ───────────────────────────────────────────────────────
    private static async Task<Results<Ok<IReadOnlyList<EventListItem>>, UnauthorizedHttpResult>> GetAll(
        AppDbContext db, ICurrentUserService currentUser, ILoggerFactory loggerFactory, CancellationToken ct)
    {
        var logger = loggerFactory.CreateLogger("Events");
        var ctx    = await currentUser.ResolveAsync(ct);
        if (!ctx.IsAuthenticated)
        {
            logger.LogWarning("GetAll: unauthorized request.");
            return TypedResults.Unauthorized();
        }

        var items = await db.EventSet
            .AsNoTracking()
            .Where(e => e.UserId == ctx.Id!.Value)
            .OrderByDescending(e => e.DateTime)
            .Select(e => new
            {
                Event     = e,
                FileCount = db.StreamCircleItemSet.Count(s => s.EventId == e.Id)
            })
            .ToListAsync(ct);

        var result = items.Select(x => ToListItem(x.Event, x.FileCount)).ToList();

        logger.LogDebug("GetAll: returned {Count} events for user {UserId}.", result.Count, ctx.Id!.Value);
        return TypedResults.Ok<IReadOnlyList<EventListItem>>(result);
    }

    // ── POST /api/events ──────────────────────────────────────────────────────
    private static async Task<Results<Created<EventListItem>, UnauthorizedHttpResult>> Create(
        CreateEventRequest request,
        AppDbContext db, ICurrentUserService currentUser,
        IUrlShorterService urlShorter, HttpContext httpContext,
        ILoggerFactory loggerFactory,
        CancellationToken ct)
    {
        var logger = loggerFactory.CreateLogger("Events");
        var ctx    = await currentUser.ResolveAsync(ct);
        if (!ctx.IsAuthenticated)
        {
            logger.LogWarning("Create: unauthorized request.");
            return TypedResults.Unauthorized();
        }

        var ev = Event.Create(ctx.Id!.Value, request.Name, request.EventHeader,
            request.DateTime, request.Address, request.Description);

        var req         = httpContext.Request;
        var originalUrl = new Uri($"{req.Scheme}://{req.Host}/upload/{ev.Id}");
        var generatedUrl = await urlShorter.ShortenUrlAsync(ev.Id);
        var shortUrl    = ShortUrl.Create(ev.Id, originalUrl, generatedUrl);

        db.EventSet.Add(ev);
        db.ShortUrlSet.Add(shortUrl);

        var stats = await db.UserStatsSet.FirstOrDefaultAsync(s => s.UserId == ctx.Id.Value, ct);
        if (stats is null)
        {
            stats = UserStats.Create(ctx.Id.Value);
            db.UserStatsSet.Add(stats);
            logger.LogDebug("Create: initialising UserStats for user {UserId}.", ctx.Id.Value);
        }
        stats.OnEventAdded();

        await db.SaveChangesAsync(ct);

        logger.LogInformation("Event {EventId} created by user {UserId}. ShortUrl={ShortUrl} Name={Name}.",
            ev.Id, ctx.Id.Value, generatedUrl, ev.Name);

        return TypedResults.Created($"/api/events/{ev.Id}", ToListItem(ev, 0));
    }

    // ── GET /api/events/{id} ──────────────────────────────────────────────────
    private static async Task<Results<Ok<EventResponse>, NotFound, UnauthorizedHttpResult>> GetById(
        Guid id,
        AppDbContext db, ICurrentUserService currentUser,
        IQrCodeGeneratorService qrService, ILoggerFactory loggerFactory, CancellationToken ct)
    {
        var logger = loggerFactory.CreateLogger("Events");
        var ctx    = await currentUser.ResolveAsync(ct);
        if (!ctx.IsAuthenticated)
        {
            logger.LogWarning("GetById: unauthorized request for event {EventId}.", id);
            return TypedResults.Unauthorized();
        }

        var ev = await db.EventSet
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == id && e.UserId == ctx.Id!.Value, ct);

        if (ev is null)
        {
            logger.LogDebug("GetById: event {EventId} not found for user {UserId}.", id, ctx.Id!.Value);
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

        logger.LogDebug("GetById: event {EventId} retrieved. FileCount={FileCount}.", id, fileCount);
        return TypedResults.Ok(ToResponse(ev, fileCount, qrBase64, contentUrl));
    }

    // ── PUT /api/events/{id} ──────────────────────────────────────────────────
    private static async Task<Results<Ok<EventListItem>, NotFound, BadRequest<string>, UnauthorizedHttpResult>> Update(
        Guid id,
        UpdateEventRequest request,
        AppDbContext db, ICurrentUserService currentUser, ILoggerFactory loggerFactory, CancellationToken ct)
    {
        var logger = loggerFactory.CreateLogger("Events");
        var ctx    = await currentUser.ResolveAsync(ct);
        if (!ctx.IsAuthenticated)
        {
            logger.LogWarning("Update: unauthorized request for event {EventId}.", id);
            return TypedResults.Unauthorized();
        }

        var ev = await db.EventSet
            .FirstOrDefaultAsync(e => e.Id == id && e.UserId == ctx.Id!.Value, ct);

        if (ev is null)
        {
            logger.LogDebug("Update: event {EventId} not found for user {UserId}.", id, ctx.Id!.Value);
            return TypedResults.NotFound();
        }

        if (!ev.CanBeEdited)
        {
            logger.LogWarning("Update: event {EventId} cannot be edited (status={Status}).", id, ev.Status);
            return TypedResults.BadRequest("This event can no longer be edited.");
        }

        ev.Update(request.Name, request.EventHeader, request.DateTime, request.Address, request.Description);
        await db.SaveChangesAsync(ct);

        var fileCount = await db.StreamCircleItemSet.CountAsync(s => s.EventId == id, ct);

        logger.LogInformation("Event {EventId} updated by user {UserId}.", id, ctx.Id!.Value);
        return TypedResults.Ok(ToListItem(ev, fileCount));
    }

    // ── DELETE /api/events/{id} ───────────────────────────────────────────────
    private static async Task<Results<NoContent, NotFound, BadRequest<string>, UnauthorizedHttpResult>> Delete(
        Guid id,
        AppDbContext db, ICurrentUserService currentUser, ILoggerFactory loggerFactory, CancellationToken ct)
    {
        var logger = loggerFactory.CreateLogger("Events");
        var ctx    = await currentUser.ResolveAsync(ct);
        if (!ctx.IsAuthenticated)
        {
            logger.LogWarning("Delete: unauthorized request for event {EventId}.", id);
            return TypedResults.Unauthorized();
        }

        var ev = await db.EventSet
            .FirstOrDefaultAsync(e => e.Id == id && e.UserId == ctx.Id!.Value, ct);

        if (ev is null)
        {
            logger.LogDebug("Delete: event {EventId} not found for user {UserId}.", id, ctx.Id!.Value);
            return TypedResults.NotFound();
        }

        if (!ev.CanBeDeleted)
        {
            logger.LogWarning("Delete: event {EventId} cannot be deleted (status={Status}).", id, ev.Status);
            return TypedResults.BadRequest("Only events with status 'Waiting' can be deleted.");
        }

        db.EventSet.Remove(ev);

        var stats = await db.UserStatsSet.FirstOrDefaultAsync(s => s.UserId == ctx.Id.Value, ct);
        stats?.OnEventRemoved();

        await db.SaveChangesAsync(ct);

        logger.LogInformation("Event {EventId} deleted by user {UserId}.", id, ctx.Id!.Value);
        return TypedResults.NoContent();
    }

    // ── POST /api/events/{id}/cancel ──────────────────────────────────────────
    private static async Task<Results<Ok<EventListItem>, NotFound, BadRequest<string>, UnauthorizedHttpResult>> Cancel(
        Guid id,
        AppDbContext db, ICurrentUserService currentUser, ILoggerFactory loggerFactory, CancellationToken ct)
    {
        var logger = loggerFactory.CreateLogger("Events");
        var ctx    = await currentUser.ResolveAsync(ct);
        if (!ctx.IsAuthenticated)
        {
            logger.LogWarning("Cancel: unauthorized request for event {EventId}.", id);
            return TypedResults.Unauthorized();
        }

        var ev = await db.EventSet
            .FirstOrDefaultAsync(e => e.Id == id && e.UserId == ctx.Id!.Value, ct);

        if (ev is null)
        {
            logger.LogDebug("Cancel: event {EventId} not found for user {UserId}.", id, ctx.Id!.Value);
            return TypedResults.NotFound();
        }

        if (!ev.CanBeCancelled)
        {
            logger.LogWarning("Cancel: event {EventId} cannot be cancelled (status={Status}).", id, ev.Status);
            return TypedResults.BadRequest("This event cannot be cancelled.");
        }

        ev.Cancel();
        await db.SaveChangesAsync(ct);

        var fileCount = await db.StreamCircleItemSet.CountAsync(s => s.EventId == id, ct);

        logger.LogInformation("Event {EventId} cancelled by user {UserId}.", id, ctx.Id!.Value);
        return TypedResults.Ok(ToListItem(ev, fileCount));
    }

    // ── GET /api/events/{id}/qr.png ───────────────────────────────────────────
    private static async Task<Results<FileContentHttpResult, NotFound, UnauthorizedHttpResult>> GetQrPng(
        Guid id,
        AppDbContext db, ICurrentUserService currentUser,
        IQrCodeGeneratorService qrService, ILoggerFactory loggerFactory, CancellationToken ct)
    {
        var logger = loggerFactory.CreateLogger("Events");
        var ctx    = await currentUser.ResolveAsync(ct);
        if (!ctx.IsAuthenticated)
        {
            logger.LogWarning("GetQrPng: unauthorized request for event {EventId}.", id);
            return TypedResults.Unauthorized();
        }

        var shortUrl = await db.ShortUrlSet
            .AsNoTracking()
            .Include(s => s.Event)
            .FirstOrDefaultAsync(s => s.EventId == id && s.Event!.UserId == ctx.Id!.Value, ct);

        if (shortUrl is null)
        {
            logger.LogDebug("GetQrPng: ShortUrl not found for event {EventId}.", id);
            return TypedResults.NotFound();
        }

        var base64 = qrService.GenerateQrCode(shortUrl.GeneratedUrl.ToString());
        var bytes  = Convert.FromBase64String(base64);

        logger.LogDebug("GetQrPng: QR PNG ({Bytes} bytes) served for event {EventId}.", bytes.Length, id);
        return TypedResults.File(bytes, "image/png", $"qr-{id}.png");
    }

    // ── Helpers ───────────────────────────────────────────────────────────────
    private static EventListItem ToListItem(Event ev, int fileCount) => new(
        Id:             ev.Id,
        Name:           ev.Name,
        EventHeader:    ev.EventHeader,
        DateTime:       ev.DateTime,
        Address:        ev.Address,
        Status:         ev.Status.ToString(),
        FileCount:      fileCount,
        CanBeDeleted:   ev.CanBeDeleted,
        CanBeEdited:    ev.CanBeEdited,
        CanBeCancelled: ev.CanBeCancelled);

    private static EventResponse ToResponse(Event ev, int fileCount, string? qrBase64, string? contentUrl) => new(
        Id:             ev.Id,
        Name:           ev.Name,
        EventHeader:    ev.EventHeader,
        DateTime:       ev.DateTime,
        Address:        ev.Address,
        Description:    ev.Description,
        Status:         ev.Status.ToString(),
        FileCount:      fileCount,
        QrCodeBase64:   qrBase64,
        ContentUrl:     contentUrl,
        CanBeDeleted:   ev.CanBeDeleted,
        CanBeEdited:    ev.CanBeEdited,
        CanBeCancelled: ev.CanBeCancelled);
}
