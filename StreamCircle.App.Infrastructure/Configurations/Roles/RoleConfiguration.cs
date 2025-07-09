using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StreamCircle.App.Domain.Roles;

namespace StreamCircle.App.Infrastructure.Configurations.Roles;

public sealed class RoleConfiguration : BaseEntityTypeConfiguration<Role>
{
    public override void Configure(EntityTypeBuilder<Role> builder)
    {
        builder.ToTable("Roles");
        builder.HasKey(u => u.Key);
        builder.Property(u => u.Key).HasColumnName("Name")
                .ValueGeneratedNever()
                .IsRequired();
        builder.Property(u => u.Key).ValueGeneratedNever().IsRequired().HasMaxLength(25);
    }
}