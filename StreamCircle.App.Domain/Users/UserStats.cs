using StreamCircle.App.Domain.Common;
using StreamCircle.App.Domain.Enums;

namespace StreamCircle.App.Domain.Users;

public sealed class UserStats : NonAuditableEntity<int>
{
    public int      UserId               { get; private set; }
    public int      TotalEvents          { get; private set; }
    public int      TotalFiles           { get; private set; }
    public long     TotalUploadCount     { get; private set; }
    public long     TotalDownloadCount   { get; private set; }
    public int      TotalDeletedFiles    { get; private set; }
    public int      TotalDeletedImages   { get; private set; }
    public int      TotalDeletedVideos   { get; private set; }
    public DateTime LastUpdatedAt        { get; private set; }

    public User User { get; private set; } = null!;

    private UserStats() { }

    public static UserStats Create(int userId, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(time);
        return new()
        {
            UserId               = userId,
            TotalEvents          = 0,
            TotalFiles           = 0,
            TotalUploadCount     = 0,
            TotalDownloadCount   = 0,
            TotalDeletedFiles    = 0,
            TotalDeletedImages   = 0,
            TotalDeletedVideos   = 0,
            LastUpdatedAt        = time.GetUtcNow().UtcDateTime,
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

    public void OnFileRemoved(DateTimeOffset now, StreamType streamType)
    {
        if (TotalFiles > 0) TotalFiles--;
        TotalDeletedFiles++;
        if (streamType == StreamType.Image) TotalDeletedImages++;
        else if (streamType == StreamType.Video) TotalDeletedVideos++;
        LastUpdatedAt = now.UtcDateTime;
    }
}
