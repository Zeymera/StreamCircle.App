using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using StreamCircle.App.Domain.Enums;
using StreamCircle.App.Domain.Events;

namespace StreamCircle.App.Infrastructure.Configurations.Events;

public sealed class StreamCircleConfiguration : BaseEntityTypeConfiguration<StreamCircleItem>
{
    public override void Configure(EntityTypeBuilder<StreamCircleItem> builder)
    {
        builder.ToTable("Streams");
        builder.HasKey(u => u.Key);
        builder.Property(u => u.Key)
                .HasColumnName("Id")
                .ValueGeneratedNever()
                .IsRequired();

        builder.Property(u => u.Container).IsRequired().HasMaxLength(128);
        builder.Property(u => u.Name).IsRequired().HasMaxLength(256);
        builder.Property(u => u.DownloadCount).IsRequired().HasDefaultValue(0);
        builder.Property(u => u.UploadCount).IsRequired().HasDefaultValue(0);
        builder.Property(u => u.EventId).IsRequired();
        builder.Property(u => u.StreamType).HasColumnType("int").HasConversion(new EnumToNumberConverter<StreamType, int>());
        builder.Property(u => u.ImageType).HasColumnType("int").HasConversion(new EnumToNumberConverter<ImageType, int>());
        builder.Property(u => u.ImageSubType).HasColumnType("int").HasConversion(new EnumToNumberConverter<ImageSubType, int>());
    }
}
