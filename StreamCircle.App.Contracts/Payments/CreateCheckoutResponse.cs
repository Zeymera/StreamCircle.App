namespace StreamCircle.App.Contracts.Payments;

public sealed record CreateCheckoutResponse(
    Guid   PurchaseId,
    string CheckoutUrl);
