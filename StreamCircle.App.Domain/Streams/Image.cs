using StreamCircle.App.Domain.Enums;
namespace StreamCircle.App.Domain.Streams;

public class Image(Guid eventId, Guid userId, string name, string container, ImageType imageType = ImageType.Jpeg, ImageSubType imageSubType = ImageSubType.None, int downloadCount = 0)
: CircleStreamBase(eventId, userId, name, container, downloadCount)
{
    public ImageType ImageType { get; init; } = imageType;
    public ImageSubType ImageSubType { get; init; } = imageSubType;
    public static StreamType StreamType => StreamType.Image;
}
