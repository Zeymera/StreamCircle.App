namespace StreamCircle.App.Contracts.Files;

public sealed record ConfirmUploadRequest(
    string  FileName,
    string  ContentType,
    long    FileSizeBytes,
    string  StoredExtension,
    string? SubType = null);
