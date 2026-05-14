using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StreamCircle.App.Domain.Users;

namespace StreamCircle.App.Infrastructure.Configurations.Users;

public sealed class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> builder)
    {
        builder.ToTable("RefreshTokens");

        builder.HasKey(t => t.Id);

        builder.Property(p=>p.Id).UseIdentityColumn();

        builder.Property(p => p.UserId).IsRequired();
        builder.Property(p => p.TokenHash).IsRequired().HasMaxLength(200);
        builder.Property(p => p.ExpiresAt).IsRequired();
        builder.Property(p => p.CreatedAt).IsRequired();
        builder.Property(p => p.RevokedAt);

    builder.Property(t => t.SessionId).IsRequired();

        builder.HasIndex(t => new
        {
            t.SessionId,
            t.RevokedAt,
            t.ExpiresAt
        }).IncludeProperties(p => new { p.UserId}).IsUnique();
    
    }
}
