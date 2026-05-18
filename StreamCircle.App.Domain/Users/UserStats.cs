using StreamCircle.App.Domain.Common;

namespace StreamCircle.App.Domain.Users;

public sealed class UserStats : NonAuditableEntity<int>
{
    public int      UserId             { get; private set; }
    public int      TotalEvents        { get; private set; }
    public int      TotalFiles         { get; private set; }
    public long     TotalUploadCount   { get; private set; }
    public long     TotalDownloadCount { get; private set; }
    public DateTime LastUpdatedAt      { get; private set; }

    public User User { get; private set; } = null!;

    private UserStats() { }

    public static UserStats Create(int userId, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(time);
        return new()
        {

            UserId             = userId,
            TotalEvents        = 0,
            TotalFiles         = 0,
            TotalUploadCount   = 0,
            TotalDownloadCount = 0,
            LastUpdatedAt      = time.GetUtcNow().UtcDateTime,
        };
    }
    public void OnEventAdded(DateTimeOffset now)
    {
        TotalEvents++;
        LastUpdatedAt = now.UtcDateTime;
    }

    public void OnEventRemoved(DateTimeOffset now)
    {
        if (TotalEvents > 0) TotalEvents--;
        LastUpdatedAt = now.UtcDateTime;
    }

    public void OnFileUploaded(DateTimeOffset now)
    {
        TotalFiles++;
        TotalUploadCount++;
        LastUpdatedAt = now.UtcDateTime;
    }

    public void OnFileDownloaded(DateTimeOffset now)
    {
        TotalDownloadCount++;
        LastUpdatedAt = now.UtcDateTime;
    }

    public void OnFileRemoved(DateTimeOffset now)
    {
        if (TotalFiles > 0) TotalFiles--;
        LastUpdatedAt = now.UtcDateTime;
    }
}
