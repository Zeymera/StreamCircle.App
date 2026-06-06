using StreamCircle.App.Domain.Common;

namespace StreamCircle.App.Domain.Events;

public sealed class EventShare : Entity<Guid>
{
    private EventShare() { }

    public Guid     EventId   { get; private set; }
    public int      UserId    { get; private set; }
    /// <summary>SHA-256 hash of the raw token — used for lookup.</summary>
    public string   TokenHash { get; private set; } = "";
    /// <summary>The raw token stored so it can be returned on subsequent calls without revoking.</summary>
    public string?  RawToken  { get; private set; }
    public bool     IsActive  { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime ExpiresAt { get; private set; }

    public Event? Event { get; private set; }

    public bool IsExpired(DateTimeOffset now) => now.UtcDateTime >= ExpiresAt;
    public bool IsValidAt(DateTimeOffset now) => IsActive && !IsExpired(now);

    public static EventShare Create(
        Guid eventId, int userId, string rawToken, string tokenHash,
        TimeProvider time, int expiresInDays = 90)
    {
        ArgumentNullException.ThrowIfNull(time);
        return new()
        {
            Id        = Guid.CreateVersion7(),
            EventId   = eventId,
            UserId    = userId,
            RawToken  = rawToken,
            TokenHash = tokenHash,
            IsActive  = true,
            CreatedAt = time.GetUtcNow().UtcDateTime,
            ExpiresAt = time.GetUtcNow().UtcDateTime.AddDays(expiresInDays),
        };
    }

    public void Deactivate()                         => IsActive = false;
    public void Extend(int days, DateTimeOffset now) => ExpiresAt = now.UtcDateTime.AddDays(days);
}
