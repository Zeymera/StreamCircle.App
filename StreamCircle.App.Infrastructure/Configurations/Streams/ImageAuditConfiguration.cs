using StreamCircle.App.Domain.Streams;

namespace StreamCircle.App.Infrastructure.Configurations.Streams;
public sealed class ImageAuditConfiguration : BaseAuditConfiguration<ImageAudit>
{
    public ImageAuditConfiguration() : base("Images")
    {
    }
}


