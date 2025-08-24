using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StreamCircle.App.Domain.Users;

namespace StreamCircle.App.Infrastructure.Configurations.Users;
public sealed class UserCompanyConfiguration : BaseEntityTypeConfiguration<UserCompany>
{
    public override void Configure(EntityTypeBuilder<UserCompany> builder)
    {
        builder.ToTable("UserCompanies");

        builder.HasKey(u => u.Key);

        builder.Property(u => u.Key).HasColumnName("Id").ValueGeneratedNever();

        builder.Property(u => u.Name)
               .IsRequired()
               .HasMaxLength(128);

        builder.Property(u => u.Image);

    }
}
