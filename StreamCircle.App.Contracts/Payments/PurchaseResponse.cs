namespace StreamCircle.App.Contracts.Payments;

public sealed record PurchaseResponse(
    Guid    PurchaseId,
    string  Plan,
    string  Status,
    int     FileLimit,
    Guid?   EventId);
