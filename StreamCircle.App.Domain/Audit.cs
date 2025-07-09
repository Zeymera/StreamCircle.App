using StreamCircle.App.Domain.Abstractions;

namespace StreamCircle.App.Domain;

public abstract class Audit(
        string entityName,
        char action,
        Guid userId,
        string values) : IEntity<Guid>
{
    public Guid Key { get; set; } = Guid.CreateVersion7();
    public string EntityName { get; } = entityName;
    public char Action { get; } = action;
    public DateTime Timestamp { get; } = DateTime.UtcNow;
    public Guid UserId { get; } = userId;
    public string Values { get; } = values;
}
