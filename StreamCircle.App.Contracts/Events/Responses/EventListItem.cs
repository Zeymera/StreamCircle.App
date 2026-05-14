namespace StreamCircle.App.Contracts.Events.Responses;

public sealed record EventListItem(
    Guid Id,
    string Name,
    string EventHeader,
    DateTime DateTime,
    string? Address,
    string Status,
    int FileCount,
    bool CanBeDeleted,
    bool CanBeEdited,
    bool CanBeCancelled);
