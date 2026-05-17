namespace StreamCircle.App.Domain.Enums;

public enum PurchaseStatus
{
    Pending   = 0,   // Stripe session created, payment not yet confirmed
    Completed = 1,   // Webhook confirmed payment_status=paid
    Used      = 2,   // Event has been created with this purchase
    Expired   = 3,   // Session expired without payment
    Refunded  = 4,   // Refunded via Stripe dashboard
}
