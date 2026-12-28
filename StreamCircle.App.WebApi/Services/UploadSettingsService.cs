using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using StreamCircle.App.Domain.Enums;
using StreamCircle.App.Infrastructure;
using StreamCircle.App.WebApi.Services.Abstractions;

namespace StreamCircle.App.WebApi.Services;

internal sealed class UploadSettingsService(AppDbContext db, IMemoryCache cache) : IUploadSettingsService
{
    private static readonly TimeSpan _cacheTtl = TimeSpan.FromMinutes(5);
    private const string CacheKey = "global-settings:upload-limits";

    private sealed record AllowedFileType(string Mime, string Extension, string StreamType, string ImageType);

    public async Task<UploadLimits> GetAsync(CancellationToken ct = default)
    {
        if (cache.TryGetValue(CacheKey, out UploadLimits? cached) && cached is not null)
            return cached;

        // Single-row table; explicit OrderBy keeps the result deterministic (and silences EF's
        // "First without OrderBy" warning).
        var settings = await db.GlobalSettingsSet.AsNoTracking().OrderBy(s => s.Id).FirstAsync(ct);

        var allowed = JsonSerializer.Deserialize<List<AllowedFileType>>(settings.AllowedFileTypesJson) ?? [];

        var mimeMap = new Dictionary<string, (string Ext, StreamType St, ImageType It)>(StringComparer.OrdinalIgnoreCase);
        var extMap = new Dictionary<string, (string Ext, StreamType St, ImageType It)>(StringComparer.OrdinalIgnoreCase);

        foreach (var entry in allowed)
        {
            var meta = (entry.Extension, Enum.Parse<StreamType>(entry.StreamType), Enum.Parse<ImageType>(entry.ImageType));
            mimeMap.TryAdd(entry.Mime, meta);
            extMap.TryAdd(entry.Extension, meta);
        }

        var limits = new UploadLimits(settings.MaxImageBytes, settings.MaxVideoBytes, mimeMap, extMap);
        cache.Set(CacheKey, limits, _cacheTtl);
        return limits;
    }
}
