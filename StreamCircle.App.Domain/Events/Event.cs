using StreamCircle.App.Domain.Attributes;
using StreamCircle.App.Domain.Streams;
using StreamCircle.App.Domain.Users;

namespace StreamCircle.App.Domain.Events;

[AuditEntityName("EventsAudit")]
public sealed class Event(
    Guid userId,
    string name,
    string header,
    DateOnly date,
    TimeOnly time) : BaseEntity<Guid>
{
    public override Guid Key { get; set; } = Guid.CreateVersion7();
    public Guid UserId { get; private set; } = userId;
    public string Name { get; private set; } = name;
    public string Header { get; private set; } = header;
    public DateOnly Date { get; private set; } = date;
    public TimeOnly Time { get; private set; } = time;
    // Navigation properties
    public ICollection<Image> Images { get; private set; } = [];
    public ICollection<Video> Videos { get; private set; } = [];
    public User User { get; private set; } = default!;
}
