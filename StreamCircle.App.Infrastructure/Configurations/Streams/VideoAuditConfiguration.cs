using StreamCircle.App.Domain.Streams;

namespace StreamCircle.App.Infrastructure.Configurations.Streams;
public sealed class VideoAuditConfiguration : BaseAuditConfiguration<VideoAudit>
{
    public VideoAuditConfiguration() : base("Videos")
    {
    }

}
