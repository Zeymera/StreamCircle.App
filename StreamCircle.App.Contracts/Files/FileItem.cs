namespace StreamCircle.App.Contracts.Files;

public sealed record FileItem(
    Guid   Id,
    string OriginalName,
    string StreamType,
    long   FileSizeBytes,
    bool   HasThumbnail,
    Uri FileUrl,
    Uri ThumbnailUrl,
    DateTime CreatedAt,
    Guid? DuplicateOfFileId = null);
