using StreamCircle.App.Application.Abstractions;
using StreamCircle.App.Domain.Abstractions;
using StreamCircle.App.Domain.Events;
using StreamCircle.App.Domain.Models;

namespace StreamCircle.App.Application;

public sealed class StreamCircleService(IRepository<StreamCircleItem, Guid> streamRepository) : IStreamCircleService
{
    public async Task<StreamCircleItem?> GetByKeyAsync(Guid streamId, CancellationToken cancellationToken = default) => await streamRepository.GetByKeyAsync(streamId, cancellationToken);
    public Task<bool> DeleteAsync(StreamCircleItem streamCircleItem, CancellationToken cancellationToken = default) => throw new NotImplementedException();
    public Task<PaginatedResult<StreamCircleItem>> GetPagedStreamItemsAsync(Guid eventId, int page = 1, int size = 25, CancellationToken cancellationToken = default) => throw new NotImplementedException();
    public Task<bool> SaveAsync(StreamCircleItem streamCircleItem, CancellationToken cancellationToken = default) => throw new NotImplementedException();
    public Task<bool> UpdateAsync(StreamCircleItem streamCircleItem, CancellationToken cancellationToken = default) => throw new NotImplementedException();
}