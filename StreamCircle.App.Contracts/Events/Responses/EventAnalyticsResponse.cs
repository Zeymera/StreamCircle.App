namespace StreamCircle.App.Contracts.Events.Responses;

public sealed record EventAnalyticsResponse(
    // Totals (same as EventFileStats)
    int  TotalFiles,
    int  TotalImages,
    int  TotalVideos,
    long TotalSizeBytes,
    long TotalDownloads,
    int  QrScanCount,
    // Upload timeline — last 14 days
    IReadOnlyList<DailyUploadCount> DailyUploads,
    // Size breakdown
    long AvgFileSizeBytes,
    long LargestFileSizeBytes);

public sealed record DailyUploadCount(DateOnly Date, int Images, int Videos);
