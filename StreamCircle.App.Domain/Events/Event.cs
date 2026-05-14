using StreamCircle.App.Domain.Common;
using StreamCircle.App.Domain.Enums;
using StreamCircle.App.Domain.Users;

namespace StreamCircle.App.Domain.Events;

public sealed class Event : AuditableEntity<Guid>
{
    private Event() { }

    private Event(Guid id, int userId, string name, string header,
        DateTime dateTime, string? address, string? description)
    {
        Id          = id;
        UserId      = userId;
        Name        = name.Trim();
        EventHeader = header.Trim();
        DateTime    = dateTime.ToUniversalTime();
        Address     = string.IsNullOrWhiteSpace(address) ? null : address.Trim();
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        Status      = EventStatus.Waiting;
    }

    public int UserId { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string EventHeader { get; private set; } = string.Empty;
    public System.DateTime DateTime { get; private set; }
    public string? Address { get; private set; }
    public string? Description { get; private set; }
    public EventStatus Status { get; private set; } = EventStatus.Waiting;

    public ICollection<StreamCircleItem> Streams { get; private set; } = [];
    public User User { get; private set; } = default!;
    public ShortUrl? ShortUrl { get; private set; }

    public bool CanBeDeleted   => Status == EventStatus.Waiting;
    public bool CanBeEdited    => Status is EventStatus.Waiting or EventStatus.Active;
    public bool CanBeCancelled => Status is EventStatus.Waiting or EventStatus.Active;

    public static Event Create(int userId, string name, string header,
        System.DateTime dateTime, string? address, string? description)
        => new(Guid.CreateVersion7(), userId, name, header, dateTime, address, description);

    public void Update(string name, string header, System.DateTime dateTime,
        string? address, string? description)
    {
        Name        = name.Trim();
        EventHeader = header.Trim();
        DateTime    = dateTime.ToUniversalTime();
        Address     = string.IsNullOrWhiteSpace(address) ? null : address.Trim();
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
    }

    public void Cancel()   => Status = EventStatus.Cancelled;
    public void Activate() => Status = EventStatus.Active;
    public void Complete() => Status = EventStatus.Completed;
}
