namespace StreamCircle.App.Domain.UserRoles;
public sealed class UserRoleAudit(char action, Guid userId, string values) : Audit(nameof(UserRole), action, userId, values)
{
}