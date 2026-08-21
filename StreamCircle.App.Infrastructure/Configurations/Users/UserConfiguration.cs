using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StreamCircle.App.Domain.Users;
using StreamCircle.App.Infrastructure.Abstractions;
using StreamCircle.App.Infrastructure.Configurations;
using StreamCircle.App.Infrastructure.Convertors;

namespace StreamCircle.App.Infrastructure.Configurations.Users;
public sealed class UserConfiguration(IEmailCryptoService crypto) : IEntityTypeConfiguration<User>, ICryptoDependentConfiguration
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("Users");

        builder.HasKey(u => u.Id);

        builder.Property(u => u.Id).HasColumnName("Id").UseIdentityColumn();

        builder.Property(u => u.EmailAddress)
               .IsRequired()
               .HasConversion(new EmailCryptoConvertor(crypto))
               .HasColumnName("EmailEncrypted");

        builder.Property(u => u.EmailHash)
               .IsRequired()
               .HasMaxLength(64);

        builder.HasIndex(u => u.EmailHash).IsUnique();

        builder.Property(u => u.EmailHashVersion)
           .HasDefaultValue((short)1);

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

        builder.Property(u => u.EmailVerifiedAt);

        builder.Property(u => u.AvatarData);
        builder.Property(u => u.AvatarContentType).HasMaxLength(50);

        builder.Ignore(f => f.DisplayName);
        builder.Ignore(f => f.IsEmailVerified);


        builder.HasAuditType<User, UserAudit>();
        builder.IgnoreAudit(e => e.PasswordHash);
        builder.IgnoreAudit(e => e.EmailHash);
        // EmailAddress is encrypted at rest in this table specifically so it isn't sitting
        // around in plaintext — capturing it into the audit Snapshot would defeat that, and
        // there's no user-facing "change email" flow that would make the history useful.
        builder.IgnoreAudit(e => e.EmailAddress);
        // Unlike email there IS an edit flow for these (PUT /api/users/me), so instead of
        // dropping them entirely we keep "something changed" visible without the PII itself.
        builder.MaskAudit(e => e.FirstName, MaskName);
        builder.MaskAudit(e => e.LastName, MaskName);
    }

    // Keeps the first character and masks the rest, e.g. "Ozler" -> "O****".
    private static string? MaskName(string? value) =>
        string.IsNullOrEmpty(value) || value.Length <= 1 ? value : $"{value[0]}{new string('*', value.Length - 1)}";
}
