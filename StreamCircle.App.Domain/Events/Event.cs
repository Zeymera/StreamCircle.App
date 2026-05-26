using StreamCircle.App.Domain.Common;
using StreamCircle.App.Domain.Enums;
using StreamCircle.App.Domain.Users;

namespace StreamCircle.App.Domain.Events;

public sealed class Event : Entity<Guid>
{
    private Event() { }

    private Event(Guid id, int userId, string name, string header,
        DateTime dateTime, string? address, string? description, EventOccasion occasion)
    {
        Id          = id;
        UserId      = userId;
        Name        = name.Trim();
        EventHeader = header.Trim();
        DateTime    = DateTime.SpecifyKind(dateTime, DateTimeKind.Unspecified);
        Address     = string.IsNullOrWhiteSpace(address) ? null : address.Trim();
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        Occasion    = occasion;
        Status      = EventStatus.Waiting;
    }

    public int UserId { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string EventHeader { get; private set; } = string.Empty;
    public DateTime DateTime { get; private set; }
    public string? Address { get; private set; }
    public string? Description { get; private set; }
    public EventOccasion Occasion   { get; private set; } = EventOccasion.Other;
    public EventStatus Status      { get; private set; } = EventStatus.Waiting;
    /// <summary>Maximum number of guest uploads. 0 = no limit (legacy / unlimited plan).</summary>
    public int         FileLimit   { get; private set; }
    public byte[]? CoverImageData  { get; private set; }
    public string? CoverContentType { get; private set; }
    /// <summary>UTC timestamp the event first entered a terminal state (Completed/Cancelled/Archived). Used by the archive-reminder job.</summary>
    public DateTime? TerminalStatusAt      { get; private set; }
    /// <summary>UTC timestamp the "your data will be archived" reminder was queued. Null = not yet sent.</summary>
    public DateTime? ArchiveReminderSentAt { get; private set; }

    public ICollection<StreamCircleItem> Streams { get; private set; } = [];
    public User User { get; private set; } = default!;
    public ShortUrl? ShortUrl { get; private set; }

    public bool CanBeDeleted   => Status == EventStatus.Waiting && Streams.Count == 0;
    public bool CanBeEdited    => Status is EventStatus.Waiting or EventStatus.Active;
    public bool CanBeCancelled => Status is EventStatus.Waiting or EventStatus.Active && Streams.Count == 0;
    public bool CanBeArchived  => Status is not (EventStatus.Archived or EventStatus.Cancelled);

    public static Event Create(int userId, string name, string header,
        DateTime dateTime, string? address, string? description,
        EventOccasion occasion = EventOccasion.Other, int fileLimit = 0)
    {
        ArgumentNullException.ThrowIfNullOrEmpty(name);
        ArgumentNullException.ThrowIfNullOrEmpty(header);

        var ev = new Event(Guid.CreateVersion7(), userId, name, header, dateTime, address, description, occasion)
        {
            FileLimit = fileLimit
        };
        return ev;
    }

    public void Update(string name, string header, DateTime dateTime,
        string? address, string? description, EventOccasion occasion)
    {
        ArgumentNullException.ThrowIfNullOrEmpty(header);
        ArgumentNullException.ThrowIfNullOrEmpty(name);
        Name        = name.Trim();
        EventHeader = header.Trim();
        DateTime    = DateTime.SpecifyKind(dateTime, DateTimeKind.Unspecified);
        Address     = string.IsNullOrWhiteSpace(address) ? null : address.Trim();
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        Occasion    = occasion;
    }

    public void Cancel()   { Status = EventStatus.Cancelled; MarkTerminalIfNew(); }
    public void Activate() =>  Status = EventStatus.Active;
    public void Complete() { Status = EventStatus.Completed; MarkTerminalIfNew(); }
    public void Archive()  { Status = EventStatus.Archived;  MarkTerminalIfNew(); }

    // First transition into Completed/Cancelled/Archived starts the archive-reminder
    // clock. Subsequent transitions (e.g. Completed → Archived) don't reset it.
    private void MarkTerminalIfNew()
    {
        TerminalStatusAt ??= DateTime.UtcNow;
    }

    public void MarkArchiveReminderSent(DateTime utcNow) => ArchiveReminderSentAt = utcNow;

    public void SetCover(byte[] data, string contentType)
    {
        CoverImageData   = data;
        CoverContentType = contentType;
    }

    public void ClearCover()
    {
        CoverImageData   = null;
        CoverContentType = null;
    }
}
