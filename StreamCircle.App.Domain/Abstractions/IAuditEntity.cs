using StreamCircle.App.Domain.Attributes;

namespace StreamCircle.App.Domain.Abstractions;

public interface IAuditEntity
{
    [AuditIgnore]
    DateTime CreatedAt { get; set; }
    [AuditIgnore]
    int CreatedBy { get; set; }
    [AuditIgnore]
    DateTime? UpdatedAt { get; set; }
    [AuditIgnore]
    int? UpdatedBy { get; set; }
}
