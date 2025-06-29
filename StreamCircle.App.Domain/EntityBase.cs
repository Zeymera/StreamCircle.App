using StreamCircle.App.Domain.Abstractions;
using StreamCircle.App.Domain.Attributes;

namespace StreamCircle.App.Domain;
public abstract class EntityBase<T> : IEntity<T>
{
    [AuditIgnore]
    public abstract T Key { get; set; }
    [AuditIgnore]
    public DateTime CreatedAt { get; set; }
    [AuditIgnore]
    public int CreatedBy { get; set; }
    [AuditIgnore]
    public DateTime? UpdatedAt { get; set; }
    [AuditIgnore]
    public int? UpdatedBy { get; set; }
}
