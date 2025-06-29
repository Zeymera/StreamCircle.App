using StreamCircle.App.Domain.Abstractions;

namespace StreamCircle.App.Domain;

public abstract class Audit<T>(
        T EntityKeyValue,
        string EntityName,
        char Action,
        int UserId,
        string Values) : IEntity<Guid>
{
    public Guid Key { get; set; } = Guid.CreateVersion7();

    public string EntityName { get; } = EntityName;
    public T EntityKeyValue { get; } = EntityKeyValue;
    public char Action { get; } = Action;
    public DateTime Timestamp { get; } = DateTime.UtcNow;
    public int UserId { get; } = UserId;
    public string Values { get; } = Values;
}
