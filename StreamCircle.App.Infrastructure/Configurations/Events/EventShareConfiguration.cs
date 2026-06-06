using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StreamCircle.App.Domain.Events;

namespace StreamCircle.App.Infrastructure.Configurations.Events;

internal sealed class EventShareConfiguration : IEntityTypeConfiguration<EventShare>
{
    public void Configure(EntityTypeBuilder<EventShare> builder)
    {
        builder.ToTable("EventShares");
        builder.HasKey(s => s.Id);

        builder.Property(s => s.TokenHash).HasMaxLength(64).IsRequired();
        builder.Property(s => s.RawToken).HasMaxLength(12);
        builder.Property(s => s.UserId).IsRequired();
        builder.Property(s => s.IsActive).HasDefaultValue(true);
        builder.Property(s => s.CreatedAt).IsRequired();
        builder.Property(s => s.ExpiresAt).IsRequired();

        builder.HasIndex(s => s.TokenHash).IsUnique();
        builder.HasIndex(s => s.EventId);

        builder.HasOne(s => s.Event)
               .WithMany()
               .HasForeignKey(s => s.EventId)
               .OnDelete(DeleteBehavior.Cascade);
    }
}
