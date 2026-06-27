namespace StreamCircle.App.Contracts.Dashboard;

public sealed record DashboardStatsResponse(
    int TotalEvents,
    int ActiveEvents,
    int TotalFiles,
    int TotalUploads,
    int TotalDownloads,
    int DeletedFiles,
    int DeletedImages,
    int DeletedVideos);
