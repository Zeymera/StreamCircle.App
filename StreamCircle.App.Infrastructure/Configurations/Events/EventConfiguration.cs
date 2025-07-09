using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StreamCircle.App.Domain.Events;

namespace StreamCircle.App.Infrastructure.Configurations.Events;

public sealed class EventConfiguration : BaseEntityTypeConfiguration<Event>
{
    public override void Configure(EntityTypeBuilder<Event> builder)
    {
        builder.ToTable("Events");
        builder.HasKey(u => u.Key);
        builder.Property(u => u.Key)
                .HasColumnName("Id")
                .ValueGeneratedNever()
                .IsRequired();

        builder.Property(u => u.UserId).IsRequired();
        builder.Property(u => u.Header).IsRequired().HasMaxLength(200);
        builder.Property(u => u.Name).IsRequired().HasMaxLength(100);
        builder.Property(u => u.Date).IsRequired();
        builder.Property(u => u.Time).IsRequired();

        //builder.HasOne(u => u.User)
        //    .WithMany(u => u.Events)
        //    .HasForeignKey(u => u.UserId)
        //    .OnDelete(DeleteBehavior.NoAction);

        builder.HasMany(builder => builder.Images)
            .WithOne(image => image.Event)
            .HasForeignKey(image => image.EventId);

        builder.HasMany(builder => builder.Videos)
            .WithOne(video => video.Event)
            .HasForeignKey(video => video.EventId);
    }
}
