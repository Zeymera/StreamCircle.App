using StreamCircle.App.Domain.Events;
using StreamCircle.App.Domain.Models;

namespace StreamCircle.App.WebApi.Services.Abstractions;

internal interface IStreamCircleService
{
    Task<StreamCircleItem?> GetByKeyAsync(Guid streamId, CancellationToken cancellationToken = default);
    Task<PaginatedResult<StreamCircleItem>> GetPagedStreamItemsAsync(Guid eventId, int page = 1, int size = 25, CancellationToken cancellationToken = default);
    Task<bool> SaveAsync(StreamCircleItem streamCircleItem, CancellationToken cancellationToken = default);
    Task<bool> DeleteAsync(StreamCircleItem streamCircleItem, CancellationToken cancellationToken = default);
    Task<bool> UpdateAsync(StreamCircleItem streamCircleItem, CancellationToken cancellationToken = default);
}