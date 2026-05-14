namespace StreamCircle.App.Contracts.Events.Responses;

#pragma warning disable CA1054, CA1056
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
    bool CanBeDeleted,
    bool CanBeEdited,
    bool CanBeCancelled);
#pragma warning restore CA1054, CA1056
