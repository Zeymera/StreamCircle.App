using StreamCircle.App.Domain.Common;

namespace StreamCircle.App.Domain.Users;

public sealed class RefreshToken : Entity<long>
{
    public int UserId { get; private set; }
    public string TokenHash { get; private set; } = string.Empty;
    public DateTime ExpiresAt { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime? RevokedAt { get; private set; }
    public bool IsExpired => DateTime.UtcNow >= ExpiresAt;
    public bool IsRevoked => RevokedAt is not null;
    public bool IsActive => !IsRevoked && !IsExpired;
    public Guid SessionId { get; private set; }

    private RefreshToken() { }
    public static RefreshToken Create(int userId, string tokenHash, DateTime expiresAt) => new()
    {
        UserId    = userId,
        TokenHash = tokenHash,
        ExpiresAt = expiresAt,
        CreatedAt = DateTime.UtcNow,
        SessionId = Guid.CreateVersion7()
    };

    public void Revoke() => RevokedAt = DateTime.UtcNow;
}

