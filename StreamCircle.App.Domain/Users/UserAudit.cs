namespace StreamCircle.App.Domain.Users;

public sealed class UserAudit(char action, Guid userId, string values) : Audit(nameof(User), action, userId, values)
{
}
