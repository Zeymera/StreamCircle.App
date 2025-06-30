using StreamCircle.App.Domain.Abstractions;
using StreamCircle.App.Domain.Attributes;

namespace StreamCircle.App.Domain;

[AuditEntityName("GatheringAudit")]
public sealed class Gathering(Guid UserId, string Name, string Header, DateOnly Date, TimeOnly Time) : EntityBase<Guid>, IAuditEntity
{
    public override Guid Key { get; set; } = Guid.CreateVersion7();
    public Guid UserId { get; private set; } = UserId;
    public string Name { get; private set; } = Name;
    public string Header { get; private set; } = Header;
    public DateOnly Date { get; private set; } = Date;
    public TimeOnly Time { get; private set; } = Time;
}
