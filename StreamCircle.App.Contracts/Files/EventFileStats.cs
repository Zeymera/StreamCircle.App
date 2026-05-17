namespace StreamCircle.App.Contracts.Files;

public sealed record EventFileStats(
    int  TotalFiles,
    int  TotalImages,
    int  TotalVideos,
    long TotalSizeBytes,
    long TotalDownloads,
    int  QrScanCount);
