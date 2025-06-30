using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StreamCircle.App.Domain;

namespace StreamCircle.App.Infrastructure.Configurations;

public sealed class GatheringConfiguration : IEntityTypeConfiguration<Gathering>
{
    public void Configure(EntityTypeBuilder<Gathering> builder)
    {
        builder.ToTable("Gatherings");
        builder.HasKey(u => u.Key).HasName("Id");
        builder.Property(u => u.Key).ValueGeneratedNever();
        builder.Property(u => u.UserId).IsRequired();
        builder.Property(u => u.Header).IsRequired().HasMaxLength(200);
        builder.Property(u => u.Name).IsRequired().HasMaxLength(100);
        builder.Property(u => u.Date).IsRequired();
        builder.Property(u => u.Time).IsRequired();
        builder.Property(u => u.CreatedAt).IsRequired();
        builder.Property(u => u.CreatedBy).IsRequired();
        builder.Property(u => u.UpdatedAt);
        builder.Property(u => u.UpdatedBy);
    }
}