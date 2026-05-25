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
        builder.Property(u => u.Occasion).IsRequired().HasDefaultValue(EventOccasion.Other);
        builder.Property(u => u.FileLimit).IsRequired().HasDefaultValue(0);
        builder.Property(u => u.TerminalStatusAt);
        builder.Property(u => u.ArchiveReminderSentAt);
        // Composite index for the reminder job's main query: find terminal events
        // whose reminder hasn't fired yet, ordered by when they became terminal.
        builder.HasIndex(u => new { u.Status, u.ArchiveReminderSentAt, u.TerminalStatusAt });
        builder.Property(u => u.CoverImageData);
        builder.Property(u => u.CoverContentType).HasMaxLength(100);

        builder.HasMany(builder => builder.Streams)
            .WithOne(image => image.Event)
            .HasForeignKey(image => image.EventId);


        builder.HasOne(e => e.User);
        builder.HasOne(e => e.ShortUrl);

        builder.HasAuditType<Event, EventAudit>();
        builder.IgnoreAudit(p => p.CoverImageData);
        builder.IgnoreAudit(p => p.CoverContentType);
    }
}
