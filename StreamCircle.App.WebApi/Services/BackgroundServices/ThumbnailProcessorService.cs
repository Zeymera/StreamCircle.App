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
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var job in queue.ReadAllAsync(stoppingToken))
        {
            try   { await ProcessJobAsync(job); }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "[ThumbnailPipeline] Unhandled error for fileId={FileId}.", job.FileId);
            }
        }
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
