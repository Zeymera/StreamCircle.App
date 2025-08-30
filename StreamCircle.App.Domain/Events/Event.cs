using StreamCircle.App.Domain.Attributes;
using StreamCircle.App.Domain.Users;
namespace StreamCircle.App.Domain.Events;

[AuditEntityName(nameof(EventAudit))]
public sealed class Event(
    Guid userId,
    string name,
    string header,
    DateTime dateTime,
    string? address,
    string? description) : BaseEntity<Guid>
{
    public override Guid Key { get; set; } = Guid.CreateVersion7();
    public Guid UserId { get; private set; } = userId;
    public string Name { get; private set; } = name;
    public string Header { get; private set; } = header;
    public DateTime DateTime { get; private set; } = dateTime;
    public string? Address { get; private set; } = address;
    public string? Description { get; private set; } = description;
    // Navigation properties
    public ICollection<StreamCircleItem> Streams { get; private set; } = [];
    public User User { get; private set; } = default!;
    public ShortUrl? ShortUrl { get; private set; }
    public QrCode? QrCode { get; private set; }
    public void UpdateEvent(string name,
    string header,
    DateTime dateTime,
    string? description)
    {
        Name = name;
        Header = header;
        DateTime = dateTime;
        Description = description;
    }
}
