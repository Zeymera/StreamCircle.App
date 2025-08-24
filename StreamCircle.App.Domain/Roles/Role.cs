using StreamCircle.App.Domain.Attributes;

namespace StreamCircle.App.Domain.Roles;

[AuditEntityName(nameof(RoleAudit))]
public sealed class Role(string key) : BaseEntity<string>
{
    public override string Key { get; set; } = key;
}
