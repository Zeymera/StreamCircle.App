using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StreamCircle.App.Domain.Enums;
using StreamCircle.App.Domain.Events;

namespace StreamCircle.App.Infrastructure.Configurations.Events;

public sealed class EventConfiguration : IEntityTypeConfiguration<Event>
{
    public void Configure(EntityTypeBuilder<Event> builder)
    {
        builder.ToTable("Events");
        builder.HasKey(u => u.Id);
        builder.Property(u => u.Id)
                .ValueGeneratedNever()
                .IsRequired();

        builder.Property(u => u.UserId).IsRequired();
        builder.Property(u => u.EventHeader).IsRequired().HasMaxLength(200);
        builder.Property(u => u.Name).IsRequired().HasMaxLength(100);
        builder.Property(u => u.Address).HasMaxLength(150);
        builder.Property(u => u.DateTime).IsRequired();
        builder.Property(u => u.Description).HasMaxLength(500);
        builder.Property(u => u.Status).IsRequired().HasDefaultValue(EventStatus.Waiting);

        builder.HasMany(builder => builder.Streams)
            .WithOne(image => image.Event)
            .HasForeignKey(image => image.EventId);


        builder.HasOne(e => e.User);
        builder.HasOne(e => e.ShortUrl);

        builder.HasAuditType<Event, EventAudit>();
    }
}
