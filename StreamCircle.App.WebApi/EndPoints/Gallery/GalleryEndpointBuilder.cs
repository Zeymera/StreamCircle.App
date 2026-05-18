using Microsoft.EntityFrameworkCore;
using StreamCircle.App.Contracts.Events.Responses;
using StreamCircle.App.Contracts.Files;
using StreamCircle.App.Domain.Events;
using StreamCircle.App.Infrastructure;
using StreamCircle.App.WebApi.Services.Abstractions;
using System.Security.Cryptography;
using System.Text;

namespace StreamCircle.App.WebApi.EndPoints.Gallery;

internal static class GalleryEndpointBuilder
{
    public static IEndpointRouteBuilder MapGalleryEndPoints(this IEndpointRouteBuilder app)
    {
        // Check whether an active share exists (no raw token — see security note below)
        app.MapGet("/api/events/{eventId:guid}/share", GetShareStatus)
           .RequireAuthorization();

        // Create a new share (deactivates any existing one). Raw token is returned ONCE.
        app.MapPost("/api/events/{eventId:guid}/share", CreateShare)
           .RequireAuthorization();

        // Revoke all active shares for this event
        app.MapDelete("/api/events/{eventId:guid}/share", DeactivateShare)
           .RequireAuthorization();

        // Public gallery viewer — token in URL is the raw token; we hash it for lookup
        app.MapGet("/api/gallery/{token}", GetGallery)
           .AllowAnonymous();

        return app;
    }

    // ── GET /api/events/{eventId}/share ──────────────────────────────────────
    private static async Task<IResult> GetShareStatus(
        Guid eventId,
        AppDbContext db,
        ICurrentUserService currentUser,
        TimeProvider time,
        CancellationToken ct)
    {
        var auth = await currentUser.ResolveAsync(ct);
        if (!auth.IsAuthenticated) return TypedResults.Unauthorized();

        var belongs = await db.EventSet.AnyAsync(e => e.Id == eventId && e.UserId == auth.Id!.Value, ct);
        if (!belongs) return TypedResults.NotFound();

        var now   = time.GetUtcNow();
        var share = await db.EventShareSet.AsNoTracking()
            .Where(s => s.EventId == eventId && s.IsActive)
            .OrderByDescending(s => s.CreatedAt)
            .FirstOrDefaultAsync(ct);

        if (share is null || share.IsExpired(now))
            return TypedResults.Ok(new EventShareStatusResponse(null, false, null, null));

        return TypedResults.Ok(new EventShareStatusResponse(
            share.Id, true, share.ExpiresAt, share.CreatedAt));
    }

    // ── POST /api/events/{eventId}/share?expiresInDays=90 ────────────────────
    // The raw token is returned ONCE. It is never stored; only a SHA-256 hash is persisted.
    // If the user loses the URL, they must regenerate (old link is then revoked automatically).
    private static async Task<IResult> CreateShare(
        Guid eventId,
        AppDbContext db,
        ICurrentUserService currentUser,
        TimeProvider time,
        ILoggerFactory loggerFactory,
        HttpContext ctx,
        int expiresInDays = 90,
        CancellationToken ct = default)
    {
        expiresInDays = Math.Clamp(expiresInDays, 1, 365);

        var logger = loggerFactory.CreateLogger("Gallery");
        var auth   = await currentUser.ResolveAsync(ct);
        if (!auth.IsAuthenticated) return TypedResults.Unauthorized();

        var ev = await db.EventSet.AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == eventId && e.UserId == auth.Id!.Value, ct);
        if (ev is null) return TypedResults.NotFound();

        // Deactivate any existing shares before creating a new one
        var deactivated = await db.EventShareSet
            .Where(s => s.EventId == eventId && s.IsActive)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.IsActive, false), CancellationToken.None);

        if (deactivated > 0)
            logger.LogInformation("Revoked {Count} existing share(s) for event {EventId} before regenerating.", deactivated, eventId);

        var rawToken  = GenerateRawToken();
        var tokenHash = HashToken(rawToken);
        var share     = EventShare.Create(eventId, auth.Id!.Value, tokenHash, time, expiresInDays);
        db.EventShareSet.Add(share);
        await db.SaveChangesAsync(CancellationToken.None);

        var url = BuildGalleryUrl(ctx, rawToken);
        logger.LogInformation("Share token created for event {EventId}. Expires in {Days}d.", eventId, expiresInDays);

        return TypedResults.Ok(new EventShareResponse(
            share.Id, rawToken, new Uri(url), true, share.CreatedAt, share.ExpiresAt));
    }

    // ── DELETE /api/events/{eventId}/share ────────────────────────────────────
    private static async Task<IResult> DeactivateShare(
        Guid eventId,
        AppDbContext db,
        ICurrentUserService currentUser,
        ILoggerFactory loggerFactory,
        CancellationToken ct)
    {
        var logger = loggerFactory.CreateLogger("Gallery");
        var auth   = await currentUser.ResolveAsync(ct);
        if (!auth.IsAuthenticated) return TypedResults.Unauthorized();

        var belongs = await db.EventSet.AnyAsync(e => e.Id == eventId && e.UserId == auth.Id!.Value, ct);
        if (!belongs) return TypedResults.NotFound();

        var affected = await db.EventShareSet
            .Where(s => s.EventId == eventId && s.IsActive)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.IsActive, false), CancellationToken.None);

        logger.LogInformation("Deactivated {Count} share token(s) for event {EventId}.", affected, eventId);
        return TypedResults.NoContent();
    }

    // ── GET /api/gallery/{token} ──────────────────────────────────────────────
    private static async Task<IResult> GetGallery(
        string token,
        int page,
        int size,
        AppDbContext db,
        TimeProvider time,
        CancellationToken ct)
    {
        if (page < 1) page = 1;
        if (size < 1 || size > 60) size = 30;

        var tokenHash = HashToken(token);
        var now       = time.GetUtcNow();

        var share = await db.EventShareSet.AsNoTracking()
            .Include(s => s.Event)
            .FirstOrDefaultAsync(s => s.TokenHash == tokenHash && s.IsActive, ct);

        if (share?.Event is null) return TypedResults.NotFound();

        if (share.IsExpired(now))
        {
            // Auto-deactivate expired share (fire-and-forget)
            _ = db.EventShareSet
                .Where(s => s.Id == share.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.IsActive, false), CancellationToken.None);
            return TypedResults.NotFound();
        }

        var ev    = share.Event;
        var total = await db.StreamCircleItemSet.CountAsync(f => f.EventId == ev.Id, ct);

        var files = await db.StreamCircleItemSet.AsNoTracking()
            .Where(f => f.EventId == ev.Id)
            .OrderByDescending(f => f.CreatedAt)
            .Skip((page - 1) * size)
            .Take(size)
            .ToListAsync(ct);

        var fileItems = files.Select(f => new FileItem(
            Id:            f.Id,
            OriginalName:  f.Name,
            StreamType:    f.StreamType.ToString(),
            FileSizeBytes: f.FileSizeBytes,
            HasThumbnail:  f.StreamType == Domain.Enums.StreamType.Image,
            FileUrl:       new Uri($"/api/files/{f.Id}"),
            ThumbnailUrl:  new Uri($"/api/files/{f.Id}/thumbnail"),
            CreatedAt:     f.CreatedAt)).ToList().AsReadOnly();

        string? coverBase64 = null;
        if (ev.CoverImageData is { Length: > 0 })
            coverBase64 = $"data:{ev.CoverContentType};base64,{Convert.ToBase64String(ev.CoverImageData)}";

        return TypedResults.Ok(new GalleryResponse(
            EventName:        ev.Name,
            EventDescription: ev.Description,
            CoverImageBase64: coverBase64,
            EventDate:        ev.DateTime,
            ShareToken:       token,
            TotalFiles:       total,
            Page:             page,
            PageSize:         size,
            Files:            fileItems));
    }

    // ── Helpers ───────────────────────────────────────────────────────────────
    private static string GenerateRawToken()
    {
        // 32-char URL-safe random token (192 bits of entropy)
        var bytes = RandomNumberGenerator.GetBytes(24);
        return Convert.ToBase64String(bytes)
            .Replace('+', 'A').Replace('/', 'B').Replace('=', 'C')
            .ToLowerInvariant()[..32];
    }

    internal static string HashToken(string rawToken) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(rawToken))).ToLowerInvariant();

    private static string BuildGalleryUrl(HttpContext ctx, string rawToken)
        => $"{ctx.Request.Scheme}://{ctx.Request.Host}/gallery/{rawToken}";
}
