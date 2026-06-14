namespace StreamCircle.App.Contracts.Files;

public sealed record UploadErrorResponse(
    string Code,
    Dictionary<string, string> Params);
