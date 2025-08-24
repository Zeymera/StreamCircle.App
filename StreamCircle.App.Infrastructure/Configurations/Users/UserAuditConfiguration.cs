using StreamCircle.App.Domain.Users;

namespace StreamCircle.App.Infrastructure.Configurations.Users;

public sealed class UserAuditConfiguration : BaseAuditConfiguration<UserAudit>
{
    public UserAuditConfiguration() : base("Users")
    {

    }
}
