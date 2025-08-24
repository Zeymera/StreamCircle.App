using StreamCircle.App.Domain.Attributes;
using StreamCircle.App.Domain.Roles;
using StreamCircle.App.Domain.Users;

namespace StreamCircle.App.Domain.UserRoles;
[AuditEntityName(nameof(UserRoleAudit))]
public class UserRole(Guid userId, string roleName) : BaseEntity<Guid>
{
    public override Guid Key { get; set; } = Guid.CreateVersion7();

    public Guid UserId { get; private set; } = userId;
    public string RoleName { get; private set; } = roleName;

    // navigation properties
    public User User { get; set; } = default!;
    public ICollection<Role> Roles { get; init; } = [];
}
