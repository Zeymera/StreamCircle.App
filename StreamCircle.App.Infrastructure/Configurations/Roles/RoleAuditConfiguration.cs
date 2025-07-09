using StreamCircle.App.Domain.Roles;

namespace StreamCircle.App.Infrastructure.Configurations.Roles;

public sealed class RoleAuditConfiguration : BaseAuditConfiguration<RoleAudit>
{
    public RoleAuditConfiguration() : base("Roles")
    {
    }
}
