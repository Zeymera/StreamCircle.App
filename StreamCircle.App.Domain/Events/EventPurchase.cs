using StreamCircle.App.Domain.Common;
using StreamCircle.App.Domain.Enums;

namespace StreamCircle.App.Domain.Events;

public sealed class EventPurchase : Entity<Guid>
{
    private EventPurchase() { }

    private EventPurchase(Guid id, int userId, EventPlan plan, string stripeSessionId, DateTimeOffset now)
    {
        Id              = id;
        UserId          = userId;
        Plan            = plan;
        StripeSessionId = stripeSessionId;
        Status          = PurchaseStatus.Pending;
        CreatedAt       = now.UtcDateTime;
    }

    public int            UserId                { get; private set; }
    public EventPlan      Plan                  { get; private set; }
    public PurchaseStatus Status                { get; private set; }
    public string         StripeSessionId       { get; private set; } = string.Empty;
    public string?        StripePaymentIntentId { get; private set; }
    public Guid?          EventId               { get; private set; }
    public DateTime       CreatedAt             { get; private set; }
    public DateTime?      CompletedAt           { get; private set; }

    public bool IsAvailable => Status == PurchaseStatus.Completed;

    public static EventPurchase Create(int userId, EventPlan plan, string stripeSessionId, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(time);
        return new(Guid.CreateVersion7(), userId, plan, stripeSessionId, time.GetUtcNow()); }

    public void Complete(string? paymentIntentId, DateTimeOffset now)
    {
        if (Status != PurchaseStatus.Pending) return;
        Status                = PurchaseStatus.Completed;
        StripePaymentIntentId = paymentIntentId;
        CompletedAt           = now.UtcDateTime;
    }

    public void LinkEvent(Guid eventId)
    {
        if (Status != PurchaseStatus.Completed) return;
        EventId = eventId;
        Status  = PurchaseStatus.Used;
    }

    public void Refund() => Status = PurchaseStatus.Refunded;
}
