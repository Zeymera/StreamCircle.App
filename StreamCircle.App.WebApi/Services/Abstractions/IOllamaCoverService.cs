using StreamCircle.App.Domain.Events;

namespace StreamCircle.App.WebApi.Services.Abstractions;

internal interface IOllamaCoverService
{
    /// <summary>Generates 3 cover options in parallel. Caches the raw bytes and returns a cache key + base64 previews.</summary>
    Task<(Guid CacheKey, IReadOnlyList<string> OptionsBase64)> GenerateOptionsAsync(Event ev, CancellationToken ct = default);

    /// <summary>Retrieves previously generated option bytes from cache by key and index.</summary>
    byte[]? GetCachedOption(Guid cacheKey, int index);
}
