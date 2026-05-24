using StreamCircle.App.Domain.Enums;

namespace StreamCircle.App.Contracts.Events.Responses;

public sealed record EventResponse(
    Guid Id,
    string Name,
    string EventHeader,
    DateTime DateTime,
    string? Address,
    string? Description,
    EventOccasion Occasion,
    string Status,
    int FileCount,
    Uri? QrCodeBase64,
    Uri? ContentUrl,
    string? CoverImageBase64,
    bool CanBeDeleted,
    bool CanBeEdited,
    bool CanBeCancelled,
    bool CanBeArchived);
