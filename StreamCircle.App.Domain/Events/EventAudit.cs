
namespace StreamCircle.App.Domain.Events;

public sealed class EventAudit(char action, Guid userId, string values) : Audit(nameof(Event), action, userId, values)
{
}