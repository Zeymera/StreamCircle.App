namespace StreamCircle.App.Contracts.Events.Responses;

public sealed record EventResponse(
    Guid Id,
    string Name,
    string EventHeader,
    DateTime DateTime,
    string? Address,
    string? Description,
    string Status,
    int FileCount,
    string? QrCodeBase64,
    string? ContentUrl,
    string? CoverImageBase64,
    bool CanBeDeleted,
    bool CanBeEdited,
    bool CanBeCancelled,
    bool CanBeArchived);
