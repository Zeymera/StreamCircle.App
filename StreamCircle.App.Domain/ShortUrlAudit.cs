namespace StreamCircle.App.Domain;

public sealed class ShortUrlAudit(char Action, int UserId, string Values) : Audit(nameof(ShortUrl), Action, UserId, Values)
{

}