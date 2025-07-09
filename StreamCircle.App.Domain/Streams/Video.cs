using StreamCircle.App.Domain.Enums;
using StreamCircle.App.Domain.Events;

namespace StreamCircle.App.Domain.Streams;

public class Video(Guid eventId, Guid userId, string name, string container, int downloadCount = 0)
: CircleStreamBase(eventId, userId, name, container, downloadCount)
{
    public static StreamType StreamType => StreamType.Video;

}
