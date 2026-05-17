namespace StreamCircle.App.Contracts.Events.Requests;

public sealed record CreateEventRequest(
    string  Name,
    string  EventHeader,
    DateTime DateTime,
    string? Address,
    string? Description,
    Guid?   PurchaseId = null);
