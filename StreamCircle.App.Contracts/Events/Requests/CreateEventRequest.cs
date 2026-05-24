using StreamCircle.App.Domain.Enums;

namespace StreamCircle.App.Contracts.Events.Requests;

public sealed record CreateEventRequest(
    string  Name,
    string  EventHeader,
    DateTime DateTime,
    string? Address,
    string? Description,
    EventOccasion Occasion = EventOccasion.Other,
    Guid?   PurchaseId = null);
