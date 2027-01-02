using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using StreamCircle.App.Domain.Enums;
using StreamCircle.App.Infrastructure;
using StreamCircle.App.WebApi.Services.Abstractions;

namespace StreamCircle.App.WebApi.Services;

internal sealed class ThumbnailProcessorService(
    IThumbnailJobQueue queue,
    IServiceScopeFactory scopeFactory,
    ILogger<ThumbnailProcessorService> logger) : BackgroundService
{
    // Max videos queued per startup for backfill, so a big backlog can't flood the (single) worker at once.
    private const int BackfillBatchSize = 200;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await EnqueueMissingVideoThumbnailsAsync(stoppingToken);

        await foreach (var job in queue.ReadAllAsync(stoppingToken))
            await HandleJobAsync(job);
    }

    // A method of its own, so the trace context of one job ends with it. The job continues the trace of the request
    // that queued it (ThumbnailJob.TraceParent), so the upload and its thumbnail are one trace.
    private async Task HandleJobAsync(ThumbnailJob job)
    {
        using var activity = AppTelemetry.StartConsumer("thumbnail job", job.TraceParent);
        activity?.SetTag("thumbnail.file_id", job.FileId);

        try   { await ProcessJobAsync(job); }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            activity?.SetStatus(ActivityStatusCode.Error);
            logger.LogError(ex, "[ThumbnailPipeline] Unhandled error for fileId={FileId}.", job.FileId);
        }
    }

    // Videos uploaded before video thumbnails existed (or whose job was lost on restart) have
    // ThumbnailReady = false. Queue them once at startup; idempotent, so re-running is harmless.
    private async Task EnqueueMissingVideoThumbnailsAsync(CancellationToken ct)
    {
        // The backfilled jobs carry this trace, so each thumbnail job is a child of the backfill run.
        using var activity = AppTelemetry.StartJob("thumbnail backfill");
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var pending = await db.StreamCircleItemSet
                .AsNoTracking()
                .Where(s => s.StreamType == StreamType.Video && !s.ThumbnailReady)
                .OrderBy(s => s.CreatedAt)
                .Take(BackfillBatchSize)
                .Select(s => new { s.EventId, s.Id, s.StoredExtension, s.ImageType })
                .ToListAsync(ct);

            foreach (var v in pending)
                queue.Enqueue(new ThumbnailJob(v.EventId, v.Id, v.StoredExtension, "video/mp4", v.ImageType, IsVideo: true));

            if (pending.Count > 0)
                logger.LogInformation("[ThumbnailPipeline] Queued {Count} existing video(s) for thumbnail backfill.", pending.Count);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            activity?.SetStatus(ActivityStatusCode.Error);
            logger.LogWarning(ex, "[ThumbnailPipeline] Video thumbnail backfill skipped.");
        }
    }

    private async Task ProcessVideoJobAsync(ThumbnailJob job, IFileStorageService storage, IVideoThumbnailService videoThumbs, AppDbContext db)
    {
        // ffmpeg reads straight from R2 with range requests — the video is never buffered in memory.
        var url = storage.GeneratePresignedDownloadUrl(job.EventId, job.FileId, job.Extension, TimeSpan.FromMinutes(10));

        await using var frame = await videoThumbs.GenerateAsync(new Uri(url), CancellationToken.None);
        if (frame is null)
        {
            logger.LogWarning("[ThumbnailPipeline] No video thumbnail produced for fileId={FileId}.", job.FileId);
            return;
        }

        await storage.SaveThumbnailAsync(job.EventId, job.FileId, frame, CancellationToken.None);
        await db.StreamCircleItemSet
            .Where(s => s.Id == job.FileId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.ThumbnailReady, true), CancellationToken.None);

        logger.LogInformation("[ThumbnailPipeline] Video thumbnail saved for fileId={FileId}.", job.FileId);
    }

    private async Task ProcessJobAsync(ThumbnailJob job)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var storage = scope.ServiceProvider.GetRequiredService<IFileStorageService>();
        var thumbs  = scope.ServiceProvider.GetRequiredService<IThumbnailService>();
        var phasher = scope.ServiceProvider.GetRequiredService<IPerceptualHashService>();
        var db      = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        logger.LogInformation("[ThumbnailPipeline] Starting for fileId={FileId} ext={Ext} mime={Mime} event={EventId}.",
            job.FileId, job.Extension, job.Mime, job.EventId);

        if (job.IsVideo)
        {
            await ProcessVideoJobAsync(job, storage, scope.ServiceProvider.GetRequiredService<IVideoThumbnailService>(), db);
            return;
        }

        var original = await storage.OpenReadAsync(job.EventId, job.FileId, job.Extension, CancellationToken.None);
        if (original is null)
        {
            logger.LogWarning("[ThumbnailPipeline] R2 file not found for fileId={FileId} ext={Ext}.", job.FileId, job.Extension);
            return;
        }

        var buffer = new MemoryStream();
        await using (original)
            await original.CopyToAsync(buffer, CancellationToken.None);

        logger.LogInformation("[ThumbnailPipeline] Downloaded {Bytes} bytes from R2 for fileId={FileId}.", buffer.Length, job.FileId);

        buffer.Position = 0;
        var thumbnail = await thumbs.GenerateAsync(buffer, job.Mime, CancellationToken.None);
        if (thumbnail is not null)
        {
            await using (thumbnail)
                await storage.SaveThumbnailAsync(job.EventId, job.FileId, thumbnail, CancellationToken.None);
            logger.LogInformation("[ThumbnailPipeline] Thumbnail saved to R2 for fileId={FileId}.", job.FileId);
        }
        else
        {
            logger.LogWarning("[ThumbnailPipeline] Thumbnail generation returned null for fileId={FileId} mime={Mime}.",
                job.FileId, job.Mime);
        }

        buffer.Position = 0;
        var phash = phasher.Compute(buffer);
        if (phash is null)
        {
            logger.LogInformation("[ThumbnailPipeline] Completed (no pHash) for fileId={FileId}.", job.FileId);
            return;
        }

        // Write pHash before searching so the next job in the queue finds this file.
        await db.StreamCircleItemSet
            .Where(s => s.Id == job.FileId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.Phash, phash), CancellationToken.None);

        var duplicateOf = await FindDuplicateAsync(db, job.EventId, job.FileId, phash.Value, job.ImageType);
        if (duplicateOf is not null)
        {
            await db.StreamCircleItemSet
                .Where(s => s.Id == job.FileId)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.DuplicateOfFileId, duplicateOf), CancellationToken.None);
            logger.LogInformation("Duplicate detected: {FileId} ≈ {DuplicateOf} (event {EventId}).",
                job.FileId, duplicateOf, job.EventId);
        }

        logger.LogInformation("[ThumbnailPipeline] Completed for fileId={FileId}.", job.FileId);
    }

    private static async Task<Guid?> FindDuplicateAsync(
        AppDbContext db, Guid eventId, Guid currentFileId, long phash, ImageType imageType)
    {
        var candidates = await db.StreamCircleItemSet
            .AsNoTracking()
            .Where(s => s.EventId == eventId
                     && s.Id != currentFileId
                     && s.Phash != null
                     && s.DuplicateOfFileId == null)
            .OrderBy(s => s.CreatedAt)
            .Select(s => new { s.Id, Phash = s.Phash!.Value })
            .ToListAsync(CancellationToken.None);

        var threshold = GetHammingThreshold(imageType);
        foreach (var c in candidates)
        {
            if (IPerceptualHashService.HammingDistance(c.Phash, phash) <= threshold)
                return c.Id;
        }
        return null;
    }

    // Hamming distance thresholds tuned per format:
    //   JPEG/HEIC → re-encoding (WhatsApp, iOS export) shifts 6–9 bits → 10
    //   WebP      → lossy but less aggressive than JPEG → 8
    //   PNG/GIF   → lossless; hash stays near bit-identical → 5
    private static int GetHammingThreshold(ImageType imageType) => imageType switch
    {
        ImageType.Jpeg => 10,
        ImageType.Webp => 8,
        ImageType.Png  => 5,
        ImageType.Gif  => 5,
        _              => 10,
    };
}
