using StreamCircle.App.Domain.Common;

namespace StreamCircle.App.Domain.Emails;

public enum OutboxEmailStatus { Pending, Processing, Sent, Failed }

public sealed class OutboxEmail : NonAuditableEntity<int>
{
    private OutboxEmail() { }

    public string From { get; private set; } = default!;
    public string To { get; private set; } = default!;
    public string Subject { get; private set; } = default!;
    public string HtmlBody { get; private set; } = default!;
    public OutboxEmailStatus Status { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime? LockedAt { get; private set; }
    public DateTime? ProcessedAt { get; private set; }
    public string? ErrorMessage { get; private set; }
    public int RetryCount { get; private set; }

    /// <summary>W3C traceparent of the request that queued the e-mail, so the send continues that trace. Null for older rows.</summary>
    public string? TraceParent { get; private set; }

    public static OutboxEmail Create(string from, string to, string subject, string htmlBody, DateTime createdAt) =>
        new()
        {
            From = from,
            To = to,
            Subject = subject,
            HtmlBody = htmlBody,
            Status = OutboxEmailStatus.Pending,
            CreatedAt = createdAt,
        };

    public void SetTraceParent(string? traceParent) => TraceParent = traceParent;

    public void MarkProcessing(DateTime lockedAt)
    {
        Status = OutboxEmailStatus.Processing;
        LockedAt = lockedAt;
    }

    public void MarkSent(DateTime processedAt)
    {
        Status = OutboxEmailStatus.Sent;
        ProcessedAt = processedAt;
    }

    public void MarkFailed(string errorMessage, DateTime processedAt)
    {
        Status = OutboxEmailStatus.Failed;
        ErrorMessage = errorMessage;
        ProcessedAt = processedAt;
        RetryCount++;
    }
}
