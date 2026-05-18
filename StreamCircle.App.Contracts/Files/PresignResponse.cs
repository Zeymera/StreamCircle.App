namespace StreamCircle.App.Contracts.Files;

public sealed record PresignResponse(
    Guid   FileId,
    Uri UploadUrl,
    string StoredExtension);
