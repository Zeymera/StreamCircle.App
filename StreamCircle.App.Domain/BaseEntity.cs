using StreamCircle.App.Domain.Abstractions;
using StreamCircle.App.Domain.Attributes;

namespace StreamCircle.App.Domain;
public abstract class BaseEntity<T> : IAuditableEntity, IEntity<T>
{
    public abstract T Key { get; set; }
    [AuditIgnore]
    public DateTime CreatedAt { get; set; }
    [AuditIgnore]
    public Guid CreatedBy { get; set; }
    [AuditIgnore]
    public DateTime? UpdatedAt { get; set; }
    [AuditIgnore]
    public Guid? UpdatedBy { get; set; }
}
