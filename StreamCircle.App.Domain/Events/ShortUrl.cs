using StreamCircle.App.Domain.Common;

namespace StreamCircle.App.Domain.Events;

public sealed class ShortUrl : Entity<Guid>
{
    private ShortUrl() { }

    private ShortUrl(Guid id, Guid eventId, Uri originalUrl, Uri generatedUrl)
    {
        Id           = id;
        EventId      = eventId;
        OriginalUrl  = originalUrl;
        GeneratedUrl = generatedUrl;
        Code         = generatedUrl.Segments.Last().TrimEnd('/');
        VisitedCount = 0;
    }

    public Guid   EventId      { get; private set; }
    public Uri    OriginalUrl  { get; private set; } = default!;
    public Uri    GeneratedUrl { get; private set; } = default!;
    public string Code         { get; private set; } = string.Empty;
    public int    VisitedCount { get; private set; }

    public Event? Event { get; private set; }

    public void IncrementVisitedCount() => VisitedCount++;

    public static ShortUrl Create(Guid eventId, Uri originalUrl, Uri generatedUrl)
    {
        ArgumentNullException.ThrowIfNull(generatedUrl);
        return new(Guid.CreateVersion7(), eventId, originalUrl, generatedUrl);
    }
}
