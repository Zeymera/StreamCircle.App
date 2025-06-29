using StreamCircle.App.Domain.Attributes;

namespace StreamCircle.App.Domain.Abstractions;

public interface IEntityCanBeDelete
{
    [AuditIgnore()]
    bool CanBeDelete { get; }
}