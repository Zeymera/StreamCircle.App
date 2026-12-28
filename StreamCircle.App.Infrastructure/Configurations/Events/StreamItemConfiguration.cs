using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using StreamCircle.App.Domain.Enums;
using StreamCircle.App.Domain.Events;

namespace StreamCircle.App.Infrastructure.Configurations.Events;

public sealed class StreamCircleConfiguration : IEntityTypeConfiguration<StreamCircleItem>
{
    public void Configure(EntityTypeBuilder<StreamCircleItem> builder)
    {
        builder.ToTable("Streams");
        builder.HasKey(u => u.Id);
        builder.Property(u => u.Id)
                .HasColumnName("Id")
                .ValueGeneratedNever()
                .IsRequired();

        builder.Property(u => u.Container).IsRequired().HasMaxLength(128);
        builder.Property(u => u.Name).IsRequired().HasMaxLength(256);
        builder.Property(u => u.StoredExtension).IsRequired().HasMaxLength(16);
        builder.Property(u => u.FileSizeBytes).IsRequired().HasDefaultValue(0L);
        builder.Property(u => u.CreatedAt).IsRequired();
        builder.Property(u => u.DownloadCount).IsRequired().HasDefaultValue(0);
        builder.Property(u => u.UploadCount).IsRequired().HasDefaultValue(0);
        builder.Property(u => u.EventId).IsRequired();
        builder.Property(u => u.ThumbnailReady).IsRequired().HasDefaultValue(false);
        builder.Property(u => u.StreamType).HasColumnType("int").HasConversion(new EnumToNumberConverter<StreamType, int>());
        builder.Property(u => u.ImageType).HasColumnType("int").HasConversion(new EnumToNumberConverter<ImageType, int>());
        builder.Property(u => u.ImageSubType).HasColumnType("int").HasConversion(new EnumToNumberConverter<ImageSubType, int>());

        // Perceptual hash (64-bit) for duplicate detection. Index by (EventId, Phash)
        // so per-event duplicate lookups stay cheap as the event grows.
        builder.Property(u => u.Phash);
        builder.Property(u => u.DuplicateOfFileId);
        builder.HasIndex(u => new { u.EventId, u.Phash });
    }
}
