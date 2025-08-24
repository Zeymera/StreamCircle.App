using StreamCircle.App.Domain.Enums;

namespace StreamCircle.App.Domain.Events;

public sealed class StreamCircleItem(Guid eventId,
    string name,
    string container,
    StreamType streamType = StreamType.Image,
    ImageType imageType = ImageType.None,
    ImageSubType imageSubType = ImageSubType.None,
    int downloadCount = 0,
    int uploadCount = 0)
    : BaseEntity<Guid>()
{
    public override Guid Key { get; set; } = Guid.CreateVersion7();
    public Guid EventId { get; init; } = eventId;
    public string Name { get; init; } = name;
    public string Container { get; init; } = container;
    public int DownloadCount { get; init; } = downloadCount;
    public int UploadCount { get; init; } = uploadCount;
    public Event Event { get; private set; } = default!;
    public StreamType StreamType { get; init; } = streamType;
    public ImageType ImageType { get; init; } = imageType;
    public ImageSubType ImageSubType { get; init; } = imageSubType;
}