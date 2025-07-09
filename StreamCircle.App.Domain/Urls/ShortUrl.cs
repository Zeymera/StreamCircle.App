using StreamCircle.App.Domain.Attributes;
using StreamCircle.App.Domain.Events;
using StreamCircle.App.Domain.Users;

namespace StreamCircle.App.Domain.Urls;

[AuditEntityName("AuditUrlShorter")]
public sealed class ShortUrl(Uri originalUrl, Uri generatedUrl) : BaseEntity<Guid>
{
    public override Guid Key { get; set; } = Guid.CreateVersion7();
    public Uri OriginalUrl { get; private set; } = originalUrl;
    public Uri GeneratedUrl { get; private set; } = generatedUrl;
    public Guid EventId { get; private set; }
    public Guid UserId { get; private set; }

    // navigation Properties
    public User? User { get; private set; }
    public Event? Event { get; private set; }
}

