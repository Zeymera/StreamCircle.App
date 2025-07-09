namespace StreamCircle.App.Domain.Roles;

public sealed class RoleAudit(char action, Guid userId, string values) : Audit(nameof(Role), action, userId, values)
{
}
