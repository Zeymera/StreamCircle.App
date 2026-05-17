namespace StreamCircle.App.Contracts.Files;

public sealed record FilePageResponse(
    IReadOnlyList<FileItem> Items,
    int TotalCount,
    int Page,
    int PageSize);
