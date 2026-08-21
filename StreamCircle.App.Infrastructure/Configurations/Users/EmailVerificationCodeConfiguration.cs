using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StreamCircle.App.Domain.Users;

namespace StreamCircle.App.Infrastructure.Configurations.Users;

public sealed class EmailVerificationCodeConfiguration : IEntityTypeConfiguration<EmailVerificationCode>
{
    public void Configure(EntityTypeBuilder<EmailVerificationCode> builder)
    {
        builder.ToTable("EmailVerificationCodes");

        builder.HasKey(t => t.Id);

        builder.Property(p => p.Id).UseIdentityColumn();

        builder.Property(p => p.UserId).IsRequired();
        builder.Property(p => p.CodeHash).IsRequired().HasMaxLength(64);
        builder.Property(p => p.ExpiresAt).IsRequired();
        builder.Property(p => p.CreatedAt).IsRequired();
        builder.Property(p => p.ConsumedAt);
        builder.Property(p => p.AttemptCount).IsRequired().HasDefaultValue(0);

        builder.HasIndex(t => new { t.UserId, t.ConsumedAt, t.ExpiresAt });
    }
}
