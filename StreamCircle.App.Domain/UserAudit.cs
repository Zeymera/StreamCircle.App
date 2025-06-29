
namespace StreamCircle.App.Domain;

public sealed class UserAudit(int EntityKeyValue, char Action, int UserId, string Values) : Audit<int>(EntityKeyValue, nameof(User), Action, UserId, Values)
{
}