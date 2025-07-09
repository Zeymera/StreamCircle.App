using StreamCircle.App.Domain.Events;

namespace StreamCircle.App.Infrastructure.Configurations.Events;

public sealed class EventAuditConfiguration : BaseAuditConfiguration<EventAudit>
{
    public EventAuditConfiguration() : base("Events")
    {
    }
}