using StreamCircle.App.Domain.Events;

namespace StreamCircle.App.Domain.Streams;

public abstract class CircleStreamBase(Guid userId, Guid eventId, string name, string container, int downloadCount = 0)
    : BaseEntity<Guid>()
{
    public override Guid Key { get; set; } = Guid.CreateVersion7();
    public Guid EventId { get; init; } = eventId;
    public Guid UserId { get; init; } = userId;
    public string Name { get; init; } = name;
    public string Container { get; init; } = container;
    public int DownloadCount { get; init; } = downloadCount;
    public Event Event { get; private set; } = default!;
}
