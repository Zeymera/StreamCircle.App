using StreamCircle.App.Domain.Common;
using StreamCircle.App.Domain.Enums;

namespace StreamCircle.App.Domain.Events;

public sealed class StreamCircleItem : Entity<Guid>
{
    private StreamCircleItem() { }

    private StreamCircleItem(Guid id, Guid eventId, string name, string storedExtension,
        string container, long fileSizeBytes, StreamType streamType,
        ImageType imageType, ImageSubType imageSubType, DateTimeOffset now)
    {
        Id              = id;
        EventId         = eventId;
        Name            = name;
        StoredExtension = storedExtension;
        Container       = container;
        FileSizeBytes   = fileSizeBytes;
        CreatedAt       = now.UtcDateTime;
        StreamType      = streamType;
        ImageType       = imageType;
        ImageSubType    = imageSubType;
    }

    public Guid         EventId         { get; private set; }
    public string       Name            { get; private set; } = string.Empty;
    public string       StoredExtension { get; private set; } = string.Empty;
    public string       Container       { get; private set; } = string.Empty;
    public long         FileSizeBytes   { get; private set; }
    public DateTime     CreatedAt       { get; private set; }
    public int          DownloadCount   { get; private set; }
    public int          UploadCount     { get; private set; }
    public Event        Event           { get; private set; } = default!;
    public StreamType   StreamType      { get; private set; }
    public ImageType    ImageType       { get; private set; }
    public ImageSubType ImageSubType    { get; private set; }

    /// <summary>DCT-based perceptual hash (64-bit) used for duplicate detection. Null until thumbnail job runs.</summary>
    public long?        Phash              { get; private set; }
    /// <summary>If this image is a near-duplicate of another upload in the same event, this points to the earlier one.</summary>
    public Guid?        DuplicateOfFileId  { get; private set; }

    /// <summary>
    /// True once a server-generated thumbnail exists in storage. Images always have one conceptually
    /// (see HasThumbnail mapping); this flag is what tells the UI a *video* thumbnail is ready, so it
    /// can fall back to browser frame capture until then.
    /// </summary>
    public bool         ThumbnailReady     { get; private set; }

    public void IncrementDownloadCount() => DownloadCount++;

    /// <summary>Replaces the stored file content in-place (admin image edit).</summary>
    public void OverwriteContent(string storedExtension, long newSizeBytes)
    {
        StoredExtension   = storedExtension;
        FileSizeBytes     = newSizeBytes;
        Phash             = null;
        DuplicateOfFileId = null;
    }

    public void SetPerceptualHash(long phash, Guid? duplicateOf)
    {
        Phash = phash;
        DuplicateOfFileId = duplicateOf;
    }

    public static StreamCircleItem Create(Guid eventId, string name, string storedExtension,
        string container, long fileSizeBytes, TimeProvider time,
        StreamType streamType = StreamType.Image,
        ImageType imageType = ImageType.None,
        ImageSubType imageSubType = ImageSubType.Other)
    {
        ArgumentNullException.ThrowIfNull(time);
        return   new(Guid.CreateVersion7(), eventId, name, storedExtension,
           container, fileSizeBytes, streamType, imageType, imageSubType, time.GetUtcNow());
    }

    /// <summary>Creates with a pre-determined ID — used when the ID was issued during presign.</summary>
    public static StreamCircleItem CreateWithId(Guid id, Guid eventId, string name, string storedExtension,
        string container, long fileSizeBytes, TimeProvider time,
        StreamType streamType = StreamType.Image,
        ImageType imageType = ImageType.None,
        ImageSubType imageSubType = ImageSubType.Other)
    {
        ArgumentNullException.ThrowIfNull(time);
        return   new(id, eventId, name, storedExtension,
           container, fileSizeBytes, streamType, imageType, imageSubType, time.GetUtcNow());
    }
}
