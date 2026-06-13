using StreamCircle.App.Domain.Enums;

namespace StreamCircle.App.Contracts.Events.Responses;

public sealed record EventListItem(
    Guid Id,
    string Name,
    string EventHeader,
    DateTime DateTime,
    string? Address,
    string? Description,
    EventOccasion Occasion,
    string Status,
    int FileCount,
    bool CanBeDeleted,
    bool CanBeEdited,
    bool CanBeCancelled,
    bool CanBeArchived,
    bool HasCover = false,
    bool IsPaid = false);
