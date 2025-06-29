using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StreamCircle.App.Domain;

namespace StreamCircle.App.Infrastructure.Configurations;
public sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("Users");

        builder.HasKey(u => u.Key).HasName("Id");

        builder.Property(u => u.Key).UseIdentityByDefaultColumn();

        builder.Property(u => u.EmailAddress)
               .IsRequired()
               .HasMaxLength(200);

        builder.Property(u => u.FirstName)
               .IsRequired()
               .HasMaxLength(55);

        builder.Property(u => u.LastName)
               .IsRequired()
               .HasMaxLength(55);

        builder.Property(u => u.PhoneNumber)
               .HasMaxLength(20);

        builder.Property(u => u.CreatedAt)
               .IsRequired();

        builder.Property(u => u.CreatedBy)
               .IsRequired();

        builder.Property(u => u.UpdatedAt);

        builder.Property(u => u.UpdatedBy);
    }
}
