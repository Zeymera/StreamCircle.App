namespace StreamCircle.App.Contracts.Files;

public sealed record PresignRequest(
    string FileName,
    string ContentType,
    long   FileSizeBytes);
