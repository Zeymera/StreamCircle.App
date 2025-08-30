namespace StreamCircle.App.Domain.Events;

public sealed class ShortUrl(Uri originalUrl, Uri generatedUrl, int VisitedCount = 0) : BaseEntity<Guid>
{
    public override Guid Key { get; set; } = Guid.CreateVersion7();
    public Guid EventId { get; private set; }
    public Uri OriginalUrl { get; private set; } = originalUrl;
    public Uri GeneratedUrl { get; private set; } = generatedUrl;
    public int VisitedCount { get; private set; } = VisitedCount;


    public void IncrementVisitedCount() => VisitedCount++;
    // navigation Properties
    public Event? Event { get; private set; }
}

