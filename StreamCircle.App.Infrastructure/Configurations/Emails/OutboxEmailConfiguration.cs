using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StreamCircle.App.Domain.Emails;
using StreamCircle.App.Infrastructure.Abstractions;
using StreamCircle.App.Infrastructure.Configurations;
using StreamCircle.App.Infrastructure.Convertors;

namespace StreamCircle.App.Infrastructure.Configurations.Emails;

internal sealed class OutboxEmailConfiguration(IEmailCryptoService crypto) : IEntityTypeConfiguration<OutboxEmail>, ICryptoDependentConfiguration
{
    public void Configure(EntityTypeBuilder<OutboxEmail> builder)
    {
        builder.ToTable("OutboxEmails");

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).UseIdentityColumn();

        builder.Property(e => e.From).IsRequired().HasMaxLength(200);
        builder.Property(e => e.To)
               .IsRequired()
               .HasConversion(new EmailCryptoConvertor(crypto))
               .HasColumnName("ToEncrypted");
        builder.Property(e => e.Subject).IsRequired().HasMaxLength(500);
        builder.Property(e => e.HtmlBody).IsRequired().HasColumnType("text");
        builder.Property(e => e.Status)
               .IsRequired()
               .HasConversion<string>()
               .HasMaxLength(20);
        builder.Property(e => e.ErrorMessage).HasMaxLength(2000);
        // "00-<32 hex trace id>-<16 hex span id>-<2 hex flags>" is always 55 characters.
        builder.Property(e => e.TraceParent).HasMaxLength(55);

        builder.HasIndex(e => new { e.Status, e.CreatedAt });
    }
}
