using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using StreamCircle.App.Domain.Users;
using StreamCircle.App.Infrastructure;
using StreamCircle.App.WebApi.Services.Abstractions;

namespace StreamCircle.App.WebApi.Services;

internal sealed class CurrentUserService(
    IHttpContextAccessor httpAccessor,
    AppDbContext db,
    TimeProvider time,
    ILogger<CurrentUserService> logger) : ICurrentUserService
{
    public bool IsAuthenticated => httpAccessor.HttpContext?.User?.Identity?.IsAuthenticated == true;

    public async Task<CurrentUser> ResolveAsync(CancellationToken ct = default)
    {
        var principal = httpAccessor.HttpContext?.User;
        if (principal?.Identity?.IsAuthenticated != true)
        {
            logger.LogDebug("ResolveAsync: no authenticated principal in HttpContext.");
            return CurrentUser.Anonymous;
        }

        var sub = principal.FindFirstValue(JwtRegisteredClaimNames.Sub);
        if (!Guid.TryParse(sub, out var sessionId))
        {
            logger.LogWarning("ResolveAsync: JWT sub claim is missing or not a valid Guid. Value={Sub}", sub);
            return CurrentUser.Anonymous;
        }

        var now   = time.GetUtcNow().UtcDateTime;
        var token = await db.RefreshTokenSet
            .AsNoTracking()
            .Select(s => new { s.UserId, s.SessionId, s.RevokedAt, s.ExpiresAt })
            .FirstOrDefaultAsync(t => t.SessionId == sessionId
                                   && t.RevokedAt == null
                                   && t.ExpiresAt > now, ct);

        if (token is null)
        {
            logger.LogWarning("ResolveAsync: session {SessionId} not found, revoked, or expired.", sessionId);
            return CurrentUser.Anonymous;
        }
        

        logger.LogDebug("ResolveAsync: session {SessionId} resolved to user {UserId}.", sessionId, token.UserId);
        return new CurrentUser(new UserId(token.UserId));
    }
}
