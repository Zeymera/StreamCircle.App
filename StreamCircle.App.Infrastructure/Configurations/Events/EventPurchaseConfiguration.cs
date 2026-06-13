using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StreamCircle.App.Domain.Events;

namespace StreamCircle.App.Infrastructure.Configurations.Events;

public sealed class EventPurchaseConfiguration : IEntityTypeConfiguration<EventPurchase>
{
    public void Configure(EntityTypeBuilder<EventPurchase> builder)
    {
        builder.ToTable("EventPurchases");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever().IsRequired();

        builder.Property(p => p.UserId).IsRequired();
        builder.Property(p => p.PlanId).IsRequired();
        builder.Property(p => p.Status).IsRequired();
        builder.Property(p => p.StripeSessionId).IsRequired().HasMaxLength(200);
        builder.Property(p => p.StripePaymentIntentId).HasMaxLength(200);
        builder.Property(p => p.EventId);
        builder.Property(p => p.Currency).IsRequired().HasMaxLength(3);
        builder.Property(p => p.Amount).IsRequired().HasColumnType("numeric(10,2)").HasDefaultValue(0m);
        builder.Property(p => p.IsRefunded).IsRequired().HasDefaultValue(false);
        builder.Property(p => p.StripeRefundId).HasMaxLength(200);
        builder.Property(p => p.CreatedAt).IsRequired();
        builder.Property(p => p.CompletedAt);

        builder.HasIndex(p => p.StripeSessionId).IsUnique();
        builder.HasIndex(p => p.UserId);
        builder.HasIndex(p => p.EventId);
    }
}
