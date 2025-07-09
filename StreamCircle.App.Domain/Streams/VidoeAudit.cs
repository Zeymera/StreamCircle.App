namespace StreamCircle.App.Domain.Streams;

public sealed class VideoAudit(char action, Guid userId, string values) : Audit(nameof(VideoAudit), action, userId, values)
{
}