namespace StreamCircle.App.Contracts.Payments;

public sealed record PurchaseResponse(
    Guid    PurchaseId,
    string  PlanId,
    string  Status,
    int     FileLimit,
    Guid?   EventId);
