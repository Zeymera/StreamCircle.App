using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using StreamCircle.App.Domain.Users;
using StreamCircle.App.Infrastructure;
using StreamCircle.App.WebApi.Services.Abstractions;

namespace StreamCircle.App.WebApi.Services;

internal sealed class CurrentUserService(
    IHttpContextAccessor httpAccessor,
    AppDbContext db,
    TimeProvider time,
    IMemoryCache memoryCache,
    ILogger<CurrentUserService> logger) : ICurrentUserService
{
    public bool IsAuthenticated => httpAccessor.HttpContext?.User?.Identity?.IsAuthenticated == true;

    private static readonly TimeSpan SessionCacheTtl = TimeSpan.FromMinutes(5);
    private const string HttpItemKey   = "__current_user";
    private const string MemCachePrefix = "session:";

    public async Task<CurrentUser> ResolveAsync(CancellationToken ct = default)
    {
        // 1 — within-request cache (HttpContext.Items): free
        if (httpAccessor.HttpContext?.Items[HttpItemKey] is CurrentUser cached)
            return cached;

        var principal = httpAccessor.HttpContext?.User;
        if (principal?.Identity?.IsAuthenticated != true)
        {
            logger.LogDebug("ResolveAsync: no authenticated principal.");
            return StoreInHttpContext(CurrentUser.Anonymous);
        }

        var sub = principal.FindFirstValue(JwtRegisteredClaimNames.Sub);
        if (!Guid.TryParse(sub, out var sessionId))
        {
            logger.LogWarning("ResolveAsync: JWT sub is missing or not a Guid. Value={Sub}", sub);
            return StoreInHttpContext(CurrentUser.Anonymous);
        }

        // 2 — cross-request memory cache keyed by session ID (5-minute TTL)
        var memKey = MemCachePrefix + sessionId;
        if (memoryCache.TryGetValue(memKey, out CurrentUser? memoryCached) && memoryCached is not null)
        {
            logger.LogDebug("ResolveAsync: session {SessionId} served from memory cache.", sessionId);
            return StoreInHttpContext(memoryCached);
        }

        // 3 — DB lookup; only authenticated users are cached — revoked sessions are always re-checked
        var now   = time.GetUtcNow().UtcDateTime;
        var token = await db.RefreshTokenSet.AsNoTracking()
            .Where(t => t.SessionId == sessionId && t.RevokedAt == null && t.ExpiresAt > now)
            .Select(s => new { s.UserId })
            .FirstOrDefaultAsync(ct);

        if (token is null)
        {
            logger.LogWarning("ResolveAsync: session {SessionId} not found, revoked, or expired.", sessionId);
            return StoreInHttpContext(CurrentUser.Anonymous);
        }

        var user = new CurrentUser(new UserId(token.UserId));
        memoryCache.Set(memKey, user, SessionCacheTtl);
        logger.LogDebug("ResolveAsync: session {SessionId} resolved to user {UserId} and cached for {Ttl}.",
            sessionId, token.UserId, SessionCacheTtl);
        return StoreInHttpContext(user);
    }

    private CurrentUser StoreInHttpContext(CurrentUser user)
    {
        if (httpAccessor.HttpContext is not null)
            httpAccessor.HttpContext.Items[HttpItemKey] = user;
        return user;
    }
}
