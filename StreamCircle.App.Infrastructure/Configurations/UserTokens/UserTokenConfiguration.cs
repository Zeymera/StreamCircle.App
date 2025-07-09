using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StreamCircle.App.Domain.UserTokens;

namespace StreamCircle.App.Infrastructure.Configurations.UserTokens;
public sealed class UserTokenConfiguration : IEntityTypeConfiguration<UserToken>
{
    public void Configure(EntityTypeBuilder<UserToken> builder)
    {
        builder.ToTable("UserTokens");

        builder.HasKey(u => u.Key);

        builder.Property(u => u.Key).HasColumnName("Id").ValueGeneratedNever();

        builder.Property(u => u.Token)
               .IsRequired()
               .HasMaxLength(1000);

        builder.Property(u => u.RefreshToken)
               .IsRequired();
    }
}