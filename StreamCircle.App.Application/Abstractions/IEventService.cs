using StreamCircle.App.Domain.Events;
using StreamCircle.App.Domain.Models;

namespace StreamCircle.App.Application.Abstractions;

public interface IEventService
{
    Task<Event?> GetByKeyAsync(Guid userId, Guid eventId, CancellationToken cancellationToken = default);
    Task<PaginatedResult<Event>> GetPagedEventsAsync(Guid userId, int page = 1, int size = 25, CancellationToken cancellationToken = default);
    Task<bool> SaveAsync(Guid userId, Event @event, CancellationToken cancellationToken = default);
    Task<bool> DeleteAsync(Guid userId, Event @event, CancellationToken cancellationToken = default);
    Task<bool> UpdateAsync(Guid userId, Event @event, CancellationToken cancellationToken = default);
}