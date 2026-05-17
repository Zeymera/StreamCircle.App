namespace StreamCircle.App.Contracts.Files;

public sealed record FileItem(
    Guid   Id,
    string OriginalName,
    string StreamType,
    long   FileSizeBytes,
    bool   HasThumbnail,
    string FileUrl,
    string ThumbnailUrl,
    DateTime CreatedAt);
