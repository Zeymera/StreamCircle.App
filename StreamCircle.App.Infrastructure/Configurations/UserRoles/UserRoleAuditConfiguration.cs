using StreamCircle.App.Domain.UserRoles;
using StreamCircle.App.Infrastructure.Configurations;

namespace StreamCircle.App.Domain.Users;
public sealed class UserRoleAuditConfiguration : BaseAuditConfiguration<UserRoleAudit>
{
    public UserRoleAuditConfiguration() : base("UserRoles")
    {
    }
}