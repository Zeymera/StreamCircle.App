using StreamCircle.App.Domain.Enums;

namespace StreamCircle.App.WebApi.Services.Abstractions;

internal sealed record UploadLimits(
    long MaxImageBytes,
    long MaxVideoBytes,
    IReadOnlyDictionary<string, (string Ext, StreamType St, ImageType It)> MimeMap,
    IReadOnlyDictionary<string, (string Ext, StreamType St, ImageType It)> ExtMap);

internal interface IUploadSettingsService
{
    Task<UploadLimits> GetAsync(CancellationToken ct = default);
}
