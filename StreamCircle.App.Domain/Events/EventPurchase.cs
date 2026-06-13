using StreamCircle.App.Domain.Common;
using StreamCircle.App.Domain.Enums;

namespace StreamCircle.App.Domain.Events;

public sealed class EventPurchase : Entity<Guid>
{
    private EventPurchase() { }

    private EventPurchase(Guid id, int userId, EventPlan planId, string stripeSessionId, Guid eventId, string currency, DateTimeOffset now)
    {
        Id              = id;
        UserId          = userId;
        PlanId          = planId;
        StripeSessionId = stripeSessionId;
        EventId         = eventId;
        Currency        = currency;
        Status          = PurchaseStatus.Pending;
        CreatedAt       = now.UtcDateTime;
    }

    public int            UserId                { get; private set; }
    public EventPlan      PlanId                { get; private set; }
    public PurchaseStatus Status                { get; private set; }
    public string         StripeSessionId       { get; private set; } = string.Empty;
    public string?        StripePaymentIntentId { get; private set; }
    public Guid?          EventId               { get; private set; }
    public string         Currency              { get; private set; } = string.Empty;
    public decimal        Amount                { get; private set; }
    public bool           IsRefunded            { get; private set; }
    public string?        StripeRefundId        { get; private set; }
    public DateTime       CreatedAt             { get; private set; }
    public DateTime?      CompletedAt           { get; private set; }

    public bool IsAvailable => Status == PurchaseStatus.Completed;

    public static EventPurchase Create(int userId, EventPlan planId, string stripeSessionId, Guid eventId, string currency, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(time);
        return new(Guid.CreateVersion7(), userId, planId, stripeSessionId, eventId, currency, time.GetUtcNow()); }

    public void SetAmount(decimal amount) => Amount = amount;

    public void Complete(string? paymentIntentId, DateTimeOffset now)
    {
        if (Status != PurchaseStatus.Pending) return;
        Status                = PurchaseStatus.Completed;
        StripePaymentIntentId = paymentIntentId;
        CompletedAt           = now.UtcDateTime;
    }

    public void LinkEvent()
    {
        if (Status != PurchaseStatus.Completed) return;
        Status = PurchaseStatus.Used;
    }

    public void Refund(string? refundId = null)
    {
        Status         = PurchaseStatus.Refunded;
        IsRefunded     = true;
        StripeRefundId = refundId;
    }
}
