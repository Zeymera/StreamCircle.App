using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StreamCircle.App.Domain;

namespace StreamCircle.App.Infrastructure.Configurations;

public sealed class GatheringAuditConfiguration : IEntityTypeConfiguration<GatheringAudit>
{
    public void Configure(EntityTypeBuilder<GatheringAudit> builder)
    {
        builder.ToTable("Gatherings", schema: "Audit");
        builder.HasKey(x => x.Key).HasName("Id");
        builder.Property(x => x.Key).ValueGeneratedNever();
        builder.Property(x => x.EntityName).HasMaxLength(50).IsRequired();
        builder.Property(x => x.Action).IsRequired().HasMaxLength(1);
        builder.Property(x => x.Timestamp).IsRequired();
        builder.Property(x => x.UserId).IsRequired();
        builder.Property(x => x.Values).HasColumnType("jsonb");
    }
}
