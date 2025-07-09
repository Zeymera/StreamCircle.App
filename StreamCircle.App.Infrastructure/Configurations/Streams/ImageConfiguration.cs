using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StreamCircle.App.Domain.Streams;

namespace StreamCircle.App.Infrastructure.Configurations.Streams;
public sealed class ImageConfiguration : BaseEntityTypeConfiguration<Image>
{
    public override void Configure(EntityTypeBuilder<Image> builder)
    {
        builder.ToTable("Images");
        builder.HasKey(u => u.Key);
        builder.Property(u => u.Key)
                .HasColumnName("Id")
                .ValueGeneratedNever()
                .IsRequired();
        builder.Property(u => u.Container).IsRequired().HasMaxLength(128);
        builder.Property(u => u.Name).IsRequired().HasMaxLength(256);
        builder.Property(u => u.DownloadCount).IsRequired().HasDefaultValue(0);
        builder.Property(u => u.EventId).IsRequired();
        builder.Property(u => u.UserId).IsRequired();
    }
}


