using StreamCircle.App.Domain.Common;

namespace StreamCircle.App.Domain.Users;

public sealed class UserStats : NonAuditableEntity<int>
{
    public int UserId { get; private set; }
    public int TotalEvents { get; private set; }
    public int TotalFiles { get; private set; }
    public long TotalUploadCount { get; private set; }
    public long TotalDownloadCount { get; private set; }
    public DateTime LastUpdatedAt { get; private set; }

    public User User { get; private set; } = null!;

    private UserStats() { }

    public static UserStats Create(int userId) => new()
    {
        UserId            = userId,
        TotalEvents       = 0,
        TotalFiles        = 0,
        TotalUploadCount  = 0,
        TotalDownloadCount = 0,
        LastUpdatedAt     = DateTime.UtcNow,
    };

    public void OnEventAdded()
    {
        TotalEvents++;
        LastUpdatedAt = DateTime.UtcNow;
    }

    public void OnEventRemoved()
    {
        if (TotalEvents > 0) TotalEvents--;
        LastUpdatedAt = DateTime.UtcNow;
    }

    public void OnFileUploaded()
    {
        TotalFiles++;
        TotalUploadCount++;
        LastUpdatedAt = DateTime.UtcNow;
    }

    public void OnFileDownloaded()
    {
        TotalDownloadCount++;
        LastUpdatedAt = DateTime.UtcNow;
    }

    public void OnFileRemoved()
    {
        if (TotalFiles > 0) TotalFiles--;
        LastUpdatedAt = DateTime.UtcNow;
    }
}
