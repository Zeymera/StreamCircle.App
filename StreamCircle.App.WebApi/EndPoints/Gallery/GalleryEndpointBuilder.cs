using Microsoft.EntityFrameworkCore;
using StreamCircle.App.Contracts.Common;
using StreamCircle.App.Contracts.Events.Responses;
using StreamCircle.App.Contracts.Files;
using StreamCircle.App.Domain.Events;
using StreamCircle.App.Infrastructure;
using StreamCircle.App.WebApi.Filters;
using StreamCircle.App.WebApi.Services.Abstractions;
using System.Security.Cryptography;
using System.Text;
using static StreamCircle.App.WebApi.Extensions.ApiResultExtensions;

namespace StreamCircle.App.WebApi.EndPoints.Gallery;

internal static class GalleryEndpointBuilder
{
    public static IEndpointRouteBuilder MapGalleryEndPoints(this IEndpointRouteBuilder app)
    {
        // Check whether an active share exists (no raw token — see security note below)
        app.MapGet("/api/events/{eventId:guid}/share", GetShareStatus)
           .RequireAuthorization()
           .AddEndpointFilter<ResolvedUserFilter>();

        app.MapPost("/api/events/{eventId:guid}/share", CreateShare)
           .RequireAuthorization()
           .AddEndpointFilter<ResolvedUserFilter>();

        app.MapDelete("/api/events/{eventId:guid}/share", DeactivateShare)
           .RequireAuthorization()
           .AddEndpointFilter<ResolvedUserFilter>();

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
        var auth    = await currentUser.ResolveAsync(ct);
        var belongs = await db.EventSet.AnyAsync(e => e.Id == eventId && e.UserId == auth.Id!.Value, ct);
        if (!belongs) return ApiNotFound("event_not_found", "Event not found.");

        var now = time.GetUtcNow();
        var share = await db.EventShareSet.AsNoTracking()
            .Where(s => s.EventId == eventId && s.IsActive)
            .OrderByDescending(s => s.CreatedAt)
            .FirstOrDefaultAsync(ct);

        if (share is null || share.IsExpired(now))
            return ApiOk(new EventShareStatusResponse(null, false, null, null));

        return ApiOk(new EventShareStatusResponse(
            share.Id, true, share.ExpiresAt, share.CreatedAt));
    }

    // ── POST /api/events/{eventId}/share?expiresInDays=90 ────────────────────
    private static async Task<IResult> CreateShare(
        Guid eventId,
        AppDbContext db,
        ICurrentUserService currentUser,
        TimeProvider time,
        ILoggerFactory loggerFactory,
        IConfiguration configuration,
        HttpContext ctx,
        int expiresInDays = 90,
        CancellationToken ct = default)
    {
        expiresInDays = Math.Clamp(expiresInDays, 1, 365);

        var logger = loggerFactory.CreateLogger("Gallery");
        var auth   = await currentUser.ResolveAsync(ct);
        var ev     = await db.EventSet.AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == eventId && e.UserId == auth.Id!.Value, ct);
        if (ev is null) return ApiNotFound("event_not_found", "Event not found.");

        var now = time.GetUtcNow();

        // Return the existing active share if it still has a stored raw token.
        var existing = await db.EventShareSet
            .FirstOrDefaultAsync(s => s.EventId == eventId && s.IsActive, ct);

        if (existing is not null && !existing.IsExpired(now) && existing.RawToken is not null)
        {
            var existingUrl = BuildGalleryUrl(ctx, existing.RawToken, configuration);
            logger.LogInformation("Returning existing share for event {EventId}.", eventId);
            return ApiOk(new EventShareResponse(
                existing.Id, existing.RawToken, new Uri(existingUrl),
                true, existing.CreatedAt, existing.ExpiresAt));
        }

        // Deactivate any stale/expired/token-less shares before creating a new one.
        if (existing is not null)
        {
            await db.EventShareSet
                .Where(s => s.EventId == eventId && s.IsActive)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.IsActive, false), CancellationToken.None);
            logger.LogInformation("Revoked existing share for event {EventId} before regenerating.", eventId);
        }

        var rawToken  = GenerateRawToken();
        var tokenHash = HashToken(rawToken);
        var share     = EventShare.Create(eventId, auth.Id.Value, rawToken, tokenHash, time, expiresInDays);
        db.EventShareSet.Add(share);
        await db.SaveChangesAsync(CancellationToken.None);

        var url = BuildGalleryUrl(ctx, rawToken, configuration);
        logger.LogInformation("Share token created for event {EventId}. Expires in {Days}d.", eventId, expiresInDays);

        return ApiOk(new EventShareResponse(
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
        var logger  = loggerFactory.CreateLogger("Gallery");
        var auth    = await currentUser.ResolveAsync(ct);
        var belongs = await db.EventSet.AnyAsync(e => e.Id == eventId && e.UserId == auth.Id.Value, ct);
        if (!belongs) return ApiNotFound("event_not_found", "Event not found.");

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

        if (share?.Event is null) return ApiNotFound("gallery_not_found", "Gallery not found or no longer available.");

        if (share.IsExpired(now))
        {
            // Auto-deactivate expired share (fire-and-forget)
            _ = db.EventShareSet
                .AsNoTracking()
                .Where(s => s.Id == share.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.IsActive, false), CancellationToken.None);
            return ApiNotFound("gallery_expired", "This gallery link has expired.");
        }

        var ev    = share.Event;
        var total = await db.StreamCircleItemSet.AsNoTracking().CountAsync(f => f.EventId == ev.Id, ct);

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
            HasThumbnail:  f.StreamType == Domain.Enums.StreamType.Image || f.ThumbnailReady,
            FileUrl:       new Uri($"/api/files/{f.Id}", UriKind.Relative),
            ThumbnailUrl:  new Uri($"/api/files/{f.Id}/thumbnail", UriKind.Relative),
            CreatedAt:     f.CreatedAt)).ToList();

        string? coverBase64 = null;
        if (ev.CoverImageData is { Length: > 0 })
            coverBase64 = $"data:{ev.CoverContentType};base64,{Convert.ToBase64String(ev.CoverImageData)}";

        return ApiOk(new GalleryResponse(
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

    //// ── Helpers ───────────────────────────────────────────────────────────────
    private static string GenerateRawToken()
    {
        // 8-char URL-safe token: 6 random bytes → 8 Base64 chars (no padding) → lowercase.
        // 48 bits of entropy → ~2.8 × 10¹⁴ combinations, sufficient for a gallery link.
        var bytes = RandomNumberGenerator.GetBytes(6);
        return Convert.ToBase64String(bytes)       // exactly 8 chars, no '=' padding
            .Replace('+', 'a').Replace('/', 'b')   // replace URL-unsafe chars
            .ToLowerInvariant();
    }

    internal static string HashToken(string rawToken) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(rawToken))).ToLowerInvariant();

    private static string BuildGalleryUrl(HttpContext ctx, string rawToken, IConfiguration configuration)
    {
        // The WebApp calls the API internally over the Docker network, so ctx.Request.Host
        // is the internal Docker hostname, not the public domain. Read the real host and
        // scheme from the X-Original-Host / X-Original-Scheme headers the web app forwards,
        // just like BuildBaseUrl does in AuthenticationEndpointBuilder.
        // Falls back to AppSettings:ShortUrlBase.
        var host   = FirstHeaderValue(ctx.Request.Headers["X-Original-Host"].ToString());
        var scheme = FirstHeaderValue(ctx.Request.Headers["X-Original-Scheme"].ToString());

        var baseUrl = (!string.IsNullOrWhiteSpace(host) && !string.IsNullOrWhiteSpace(scheme))
            ? $"{scheme}://{host}".TrimEnd('/')
            : (configuration["AppSettings:ShortUrlBase"] ?? "https://streamcircle.app").TrimEnd('/');

        return $"{baseUrl}/gallery/{rawToken}";
    }

    private static string FirstHeaderValue(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
        var comma = raw.IndexOf(',', StringComparison.Ordinal);
        return (comma < 0 ? raw : raw[..comma]).Trim();
    }
}
