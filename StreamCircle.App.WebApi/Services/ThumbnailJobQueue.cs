using System.Threading.Channels;
using StreamCircle.App.WebApi.Services.Abstractions;

namespace StreamCircle.App.WebApi.Services;

internal sealed class ThumbnailJobQueue : IThumbnailJobQueue
{
    private readonly Channel<ThumbnailJob> _channel = Channel.CreateUnbounded<ThumbnailJob>(new UnboundedChannelOptions { SingleReader = true });
    public void Enqueue(ThumbnailJob job) =>
        _channel.Writer.TryWrite(job.TraceParent is null ? job with { TraceParent = AppTelemetry.CurrentTraceParent() } : job);
    public IAsyncEnumerable<ThumbnailJob> ReadAllAsync(CancellationToken ct) =>
        _channel.Reader.ReadAllAsync(ct);
}
