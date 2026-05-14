using StreamCircle.App.Domain.Events;
using StreamCircle.App.Infrastructure;


namespace StreamCircle.App.WebApi.Services;

internal sealed class EventService(AppDbContext dbContext)
{
    public async Task<Event?> GetByKeyAsync(Guid id, CancellationToken cancellationToken = default) 
        => await dbContext.EventSet.FindAsync([id], cancellationToken);

    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var @event = await GetByKeyAsync(id, cancellationToken);
        if (@event == null) return false;
        dbContext.Remove(@event);
        return (await dbContext.SaveChangesAsync(cancellationToken)) > 0;
    }

    public async Task<bool> UpdateAsync(Event @event, CancellationToken cancellationToken = default)
    {
        dbContext.Update(@event);
        return await dbContext.SaveChangesAsync(cancellationToken) > 0;
    }
}