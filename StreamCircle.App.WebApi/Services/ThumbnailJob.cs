using StreamCircle.App.Domain.Enums;

namespace StreamCircle.App.WebApi.Services;

internal sealed record ThumbnailJob(
    Guid EventId,
    Guid FileId,
    string Extension,
    string Mime,
    ImageType ImageType,
    bool IsVideo = false,
    // W3C traceparent of the request that queued the job (set by ThumbnailJobQueue), so the processing continues that trace.
    string? TraceParent = null);
