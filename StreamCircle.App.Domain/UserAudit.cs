
namespace StreamCircle.App.Domain;

public sealed class UserAudit(char Action, int UserId, string Values) : Audit(nameof(User), Action, UserId, Values)
{
}
