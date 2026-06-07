using StreamCircle.App.Contracts.Files;

namespace StreamCircle.App.Contracts.Events.Responses;

public sealed record GalleryResponse(
    string                   EventName,
    string?                  EventDescription,
    string?                  CoverImageBase64,
    DateTime                 EventDate,
    string                   ShareToken,
    int                      TotalFiles,
    int                      Page,
    int                      PageSize,
    IReadOnlyList<FileItem>  Files);
