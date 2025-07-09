using StreamCircle.App.Domain.Attributes;

namespace StreamCircle.App.Domain.Abstractions;

public interface IAuditableEntity
{
    [AuditIgnore]
    public DateTime CreatedAt { get; set; }
    [AuditIgnore]
    public Guid CreatedBy { get; set; }
    [AuditIgnore]
    public DateTime? UpdatedAt { get; set; }
    [AuditIgnore]
    public Guid? UpdatedBy { get; set; }
}