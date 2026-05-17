namespace StreamCircle.App.Contracts.Dashboard;

public sealed record DashboardEventItem(
    Guid     Id,
    string   Name,
    DateTime DateTime,
    int      FileCount,
    string   Status,
    string?  ShortUrl);
