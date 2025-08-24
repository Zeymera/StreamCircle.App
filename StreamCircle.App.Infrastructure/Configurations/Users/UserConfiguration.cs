using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StreamCircle.App.Domain.Users;

namespace StreamCircle.App.Infrastructure.Configurations.Users;
public sealed class UserConfiguration : BaseEntityTypeConfiguration<User>
{
    public override void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("Users");

        builder.HasKey(u => u.Key);

        builder.Property(u => u.Key).HasColumnName("Id").ValueGeneratedNever();

        builder.Property(u => u.EmailAddress)
               .IsRequired()
               .HasMaxLength(200);

        builder.HasIndex(u => u.EmailAddress)
            .IsUnique();

        builder.Property(u => u.FirstName)
               .IsRequired()
               .HasMaxLength(55);

        builder.Property(u => u.LastName)
               .IsRequired()
               .HasMaxLength(55);

        builder.Property(u => u.LangCode)
                .HasMaxLength(5)
                .IsRequired(false)
                .HasDefaultValue("en-Us");

        builder.Property(u => u.EmailConfirmed)
                .IsRequired();

        builder.Property(u => u.LockoutEnd)
                .IsRequired(false);

        builder.Property(u => u.LockoutEnabled).IsRequired().
            HasDefaultValue(true);

        builder.Property(u => u.AccessFailedCount)
            .IsRequired(false);

        builder.Property(u => u.PhoneNumber)
                   .HasMaxLength(20);

        //builder.HasMany(u => u.Events)
        //    .WithOne(e => e.User)
        //    .HasForeignKey(e => e.UserId);

        //builder.HasMany(u => u.UserRoles)
        //    .WithOne(e => e.User)
        //    .HasForeignKey(e => e.UserId);        
    }
}
