using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StreamCircle.App.Domain.Events;

namespace StreamCircle.App.Infrastructure.Configurations.Events;

public sealed class ShortUrlConfiguration : IEntityTypeConfiguration<ShortUrl>
{
    public void Configure(EntityTypeBuilder<ShortUrl> builder)
    {
        builder.ToTable("ShortUrls");

        builder.HasKey(u => u.Id);

        builder.Property(u => u.Id)
                .ValueGeneratedNever()
                .IsRequired();


        builder.Property(u => u.EventId).IsRequired();

        builder.Property(u => u.OriginalUrl)
               .IsRequired()
               .HasMaxLength(2048);

        builder.Property(u => u.GeneratedUrl)
               .IsRequired()
               .HasMaxLength(128);

        builder.Property(u => u.Code)
               .IsRequired()
               .HasMaxLength(32);

        builder.HasIndex(u => u.Code).IsUnique();

        builder.Property(u => u.VisitedCount)
            .IsRequired()
            .HasDefaultValue(0);

        builder.HasOne(qr => qr.Event)
               .WithOne(e => e.ShortUrl)
               .HasForeignKey<ShortUrl>(qr => qr.EventId);
    }
}