using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StreamCircle.App.Domain.Users;

namespace StreamCircle.App.Infrastructure.Configurations.Users;
public sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("Users");

        builder.HasKey(u => u.Id);

        builder.Property(u => u.Id).HasColumnName("Id").UseIdentityColumn();

        builder.Property(u => u.EmailAddress)
               .IsRequired()
               .HasMaxLength(200)
               .HasColumnType("citext");

      
        builder.Property(u => u.FirstName)
               .IsRequired()
               .HasMaxLength(55);

        builder.Property(u => u.LastName)
               .IsRequired()
               .HasMaxLength(55);

        builder.Property(u => u.LangCode)
               .IsRequired()
               .HasMaxLength(5)
               .HasDefaultValue("en");

        builder.Property(u => u.AuthProvider)
               .IsRequired()
               .HasMaxLength(30)
               .HasDefaultValue("Local");

        builder.Property(p => p.TimeZoneId).HasMaxLength(120);

        builder.Property(u => u.AvatarData);
        builder.Property(u => u.AvatarContentType).HasMaxLength(50);



        builder.HasIndex(u => u.EmailAddress)
              .IsUnique();



        builder.Ignore(f => f.DisplayName);


        builder.HasAuditType<User, UserAudit>();
        builder.IgnoreAudit(e => e.PasswordHash);
        builder.IgnoreAudit(e => e.EmailAddress);
    }
}
