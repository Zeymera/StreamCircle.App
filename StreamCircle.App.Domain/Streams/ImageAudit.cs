namespace StreamCircle.App.Domain.Streams;

public sealed class ImageAudit(char action, Guid userId, string values) : Audit(nameof(ImageAudit), action, userId, values)
{
}