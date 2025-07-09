namespace StreamCircle.App.Domain.Urls;

public sealed class ShortUrlAudit(char action, Guid userId, string values) : Audit(nameof(ShortUrl), action, userId, values)
{

}