using StreamCircle.App.Domain.Common;

namespace StreamCircle.App.Domain.Users;

public sealed class RefreshToken : Entity<long>
{
    public int       UserId    { get; private set; }
    public string    TokenHash { get; private set; } = string.Empty;
    public DateTime  ExpiresAt { get; private set; }
    public DateTime  CreatedAt { get; private set; }
    public DateTime? RevokedAt { get; private set; }
    public bool      IsRevoked => RevokedAt is not null;
    public Guid      SessionId { get; private set; }

    public bool IsExpired(DateTimeOffset now) => now.UtcDateTime >= ExpiresAt;
    public bool IsActive(DateTimeOffset now)  => !IsRevoked && !IsExpired(now);

    private RefreshToken() { }

    public static RefreshToken Create(int userId, string tokenHash, DateTime expiresAt, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(tokenHash);
        ArgumentNullException.ThrowIfNull(time);
        return   new()
        {
            UserId    = userId,
            TokenHash = tokenHash,
            ExpiresAt = expiresAt,
            CreatedAt = time.GetUtcNow().UtcDateTime,
            SessionId = Guid.CreateVersion7(),
        };
    }

    public void Revoke(DateTimeOffset now) => RevokedAt = now.UtcDateTime;
}
