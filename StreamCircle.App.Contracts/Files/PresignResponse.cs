namespace StreamCircle.App.Contracts.Files;

public sealed record PresignResponse(
    Guid   FileId,
    string UploadUrl,
    string StoredExtension);
