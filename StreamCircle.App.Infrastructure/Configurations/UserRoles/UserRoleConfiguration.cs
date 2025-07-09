using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StreamCircle.App.Domain.UserRoles;
using StreamCircle.App.Infrastructure.Configurations;

namespace StreamCircle.App.Domain.Users;
public sealed class UserRoleConfiguration : BaseEntityTypeConfiguration<UserRole>
{
    public override void Configure(EntityTypeBuilder<UserRole> builder)
    {
        builder.ToTable("UserRoles");
        builder.HasKey(u => u.Key);
        builder.Property(u => u.Key)
                .HasColumnName("Id")
                .ValueGeneratedNever()
                .IsRequired();

        builder.Property(u => u.UserId).IsRequired();
        builder.Property(u => u.RoleName).IsRequired().HasMaxLength(25);
    }
}