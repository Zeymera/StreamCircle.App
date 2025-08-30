using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StreamCircle.App.Domain.Events;

namespace StreamCircle.App.Infrastructure.Configurations.Events;

public sealed class QrCodeConfiguration : BaseEntityTypeConfiguration<QrCode>
{
    public override void Configure(EntityTypeBuilder<QrCode> builder)
    {
        builder.ToTable("QrCodes");

        builder.HasKey(u => u.Key);
        builder.Property(u => u.Key)
                .HasColumnName("Id")
                .ValueGeneratedNever()
                .IsRequired();


        builder.Property(u => u.Key).ValueGeneratedNever();
        builder.Property(u => u.Key)
               .IsRequired()
               .HasMaxLength(2048);

        builder.Property(u => u.EventId)
               .IsRequired();

        builder.HasOne(qr => qr.Event)
               .WithOne(e => e.QrCode)
               .HasForeignKey<QrCode>(qr => qr.EventId);
    }
}