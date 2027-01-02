using System.Diagnostics;

namespace StreamCircle.App.WebApi.Services;

/// <summary>
/// Tracing of work that does not run inside a request. Each run of a background job is a trace of its own, and work that a
/// request hands over (an outbox e-mail, a thumbnail job) continues the trace of that request through its W3C
/// <c>traceparent</c>, so logs, spans and metric exemplars of the whole path share one trace id.
/// </summary>
internal static class AppTelemetry
{
    /// <summary>Picked up by the tracer provider (the <c>StreamCircle.*</c> sources, see ServiceDefaults).</summary>
    public const string SourceName = "StreamCircle.App.WebApi";

    private static readonly ActivitySource _source = new(SourceName);

    /// <summary>
    /// One run of a background job, as a new trace (never a child of whatever started the loop). Everything logged or
    /// queried until the activity is disposed carries its trace id.
    /// </summary>
    public static Activity? StartJob(string name)
    {
        Activity.Current = null;
        return _source.StartActivity(name, ActivityKind.Internal);
    }

    /// <summary>
    /// Handling of one queued item. Continues the trace of the request that queued it when <paramref name="traceParent"/>
    /// is a valid W3C traceparent, otherwise it is a child of the current activity (the job run). <paramref name="runContext"/>
    /// links the handling to the job run that picked the item up.
    /// </summary>
    public static Activity? StartConsumer(string name, string? traceParent, ActivityContext runContext = default)
    {
        // A null or invalid traceparent leaves "parent" at its default, which starts the activity under the current one.
        ActivityContext.TryParse(traceParent, traceState: null, isRemote: true, out var parent);

        IEnumerable<ActivityLink>? links = runContext == default ? null : [new ActivityLink(runContext)];
        return _source.StartActivity(name, ActivityKind.Consumer, parent, links: links);
    }

    /// <summary>The W3C traceparent of the current activity (the request being handled), or null when there is none.</summary>
    public static string? CurrentTraceParent()
    {
        var activity = Activity.Current;
        return activity is { IdFormat: ActivityIdFormat.W3C } ? activity.Id : null;
    }
}
