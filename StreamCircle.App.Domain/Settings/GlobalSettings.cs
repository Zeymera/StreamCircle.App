using StreamCircle.App.Domain.Common;

namespace StreamCircle.App.Domain.Settings;

public sealed class GlobalSettings : NonAuditableEntity<int>
{
    private GlobalSettings() { }

    public long MaxImageBytes { get; private set; }
    public long MaxVideoBytes { get; private set; }

    /// <summary>
    /// JSON array of allowed upload file types: [{ "Mime": "...", "Extension": "...", "StreamType": "...", "ImageType": "..." }, ...].
    /// StreamType/ImageType are stored as the enum member names from StreamCircle.App.Domain.Enums.
    /// </summary>
    public string AllowedFileTypesJson { get; private set; } = "[]";
}
