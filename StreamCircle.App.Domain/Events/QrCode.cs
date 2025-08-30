namespace StreamCircle.App.Domain.Events;

public sealed class QrCode(Guid eventId) : BaseEntity<Guid>
{
    public override Guid Key { get; set; } = Guid.CreateVersion7();
    public Guid EventId { get; private set; } = eventId;

    // Navigation properties
    public Event? Event { get; private set; }
}
