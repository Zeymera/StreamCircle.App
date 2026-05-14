using StreamCircle.App.Domain.Events;
using StreamCircle.App.Domain.Models;
using StreamCircle.App.Infrastructure;
using StreamCircle.App.WebApi.Services.Abstractions;

namespace StreamCircle.App.WebApi.Services;

internal sealed class StreamCircleService(AppDbContext dbContext) : IStreamCircleService
{
    public async Task<StreamCircleItem?> GetByKeyAsync(Guid streamId, CancellationToken cancellationToken = default) => await dbContext.StreamCircleItemSet.FindAsync([streamId], cancellationToken);
    public async Task<bool> DeleteAsync(StreamCircleItem streamCircleItem, CancellationToken cancellationToken = default)
    {
        dbContext.StreamCircleItemSet.Remove(streamCircleItem);
        return await dbContext.SaveChangesAsync(cancellationToken) > 0;
    }
    public Task<PaginatedResult<StreamCircleItem>> GetPagedStreamItemsAsync(Guid eventId, int page = 1, int size = 25, CancellationToken cancellationToken = default)
    {
        var query = dbContext.StreamCircleItemSet.Where(x => x.EventId == eventId);
        var totalCount = query.Count();
        var items = query.Skip((page - 1) * size).Take(size).ToList();
        return Task.FromResult(new PaginatedResult<StreamCircleItem>
        {
            Items = items,
            TotalCount = totalCount,
            Page = page,
            PageSize = size
        });
    }
    public async Task<bool> SaveAsync(StreamCircleItem streamCircleItem, CancellationToken cancellationToken = default)
    {
        dbContext.StreamCircleItemSet.Add(streamCircleItem);
        return await dbContext.SaveChangesAsync(cancellationToken) > 0;
    }
    public async Task<bool> UpdateAsync(StreamCircleItem streamCircleItem, CancellationToken cancellationToken = default) {
        dbContext.StreamCircleItemSet.Update(streamCircleItem); 
        return await dbContext.SaveChangesAsync(cancellationToken) > 0;
    }
}