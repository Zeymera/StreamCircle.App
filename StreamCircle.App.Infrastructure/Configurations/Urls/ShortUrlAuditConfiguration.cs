using StreamCircle.App.Domain.Urls;

namespace StreamCircle.App.Infrastructure.Configurations.Urls;

public sealed class ShortUrlAuditConfiguration : BaseAuditConfiguration<ShortUrlAudit>
{
    public ShortUrlAuditConfiguration() : base("ShortUrls")
    {
    }
}
