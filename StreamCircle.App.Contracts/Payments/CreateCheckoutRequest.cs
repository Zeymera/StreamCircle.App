namespace StreamCircle.App.Contracts.Payments;

public sealed record CreateCheckoutRequest(Guid EventId, string Currency, string? LangCode = null);
