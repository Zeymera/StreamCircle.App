using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StreamCircle.App.Domain.Settings;

namespace StreamCircle.App.Infrastructure.Configurations.Settings;

public sealed class GlobalSettingsConfiguration : IEntityTypeConfiguration<GlobalSettings>
{
    public void Configure(EntityTypeBuilder<GlobalSettings> builder)
    {
        builder.ToTable("GlobalSettings");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever().IsRequired();

        builder.Property(s => s.MaxImageBytes).IsRequired();
        builder.Property(s => s.MaxVideoBytes).IsRequired();
        builder.Property(s => s.AllowedFileTypesJson)
            .IsRequired()
            .HasColumnType("jsonb");
    }
}
