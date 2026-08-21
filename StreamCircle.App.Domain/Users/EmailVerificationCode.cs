using StreamCircle.App.Domain.Common;

namespace StreamCircle.App.Domain.Users;

public sealed class EmailVerificationCode : Entity<long>
{
    private const int MaxAttempts = 5;

    public int       UserId       { get; private set; }
    public string    CodeHash     { get; private set; } = string.Empty;
    public DateTime  ExpiresAt    { get; private set; }
    public DateTime  CreatedAt    { get; private set; }
    public DateTime? ConsumedAt   { get; private set; }
    public int       AttemptCount { get; private set; }

    public bool IsConsumed             => ConsumedAt is not null;
    public bool IsExpired(DateTimeOffset now) => now.UtcDateTime >= ExpiresAt;
    public bool IsUsable(DateTimeOffset now)  => !IsConsumed && !IsExpired(now) && AttemptCount < MaxAttempts;

    private EmailVerificationCode() { }

    public static EmailVerificationCode Create(int userId, string codeHash, DateTime expiresAt, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(codeHash);
        ArgumentNullException.ThrowIfNull(time);
        return new()
        {
            UserId    = userId,
            CodeHash  = codeHash,
            ExpiresAt = expiresAt,
            CreatedAt = time.GetUtcNow().UtcDateTime,
        };
    }

    public void RegisterFailedAttempt() => AttemptCount++;
    public void Consume(DateTimeOffset now) => ConsumedAt = now.UtcDateTime;
}
