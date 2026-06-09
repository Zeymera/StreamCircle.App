namespace StreamCircle.App.WebApi.Services.Abstractions;

internal interface IThumbnailJobQueue
{
    void Enqueue(ThumbnailJob job);
    IAsyncEnumerable<ThumbnailJob> ReadAllAsync(CancellationToken ct);
}
