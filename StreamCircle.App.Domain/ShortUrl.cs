using StreamCircle.App.Domain.Abstractions;
using StreamCircle.App.Domain.Attributes;

namespace StreamCircle.App.Domain;

[AuditEntityName("AuditUrlShorter")]
public sealed class ShortUrl : EntityBase<Guid>, IAuditEntity
{

    public override Guid Key { get; set; } = Guid.CreateVersion7();
    public Uri? GeneratedUrl { get; private set; }
    public Guid UserId { get; private set; }
    public Guid GatheringId { get; private set; }


}
