using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StreamCircle.App.Domain;

namespace StreamCircle.App.Infrastructure.Configurations;

public abstract class BaseAuditConfiguration<T>(string tableName) :
    IEntityTypeConfiguration<T>
    where T : Audit
{
    public virtual void Configure(EntityTypeBuilder<T> builder)
    {
        builder.ToTable(tableName, schema: "Audit");
        builder.HasKey(u => u.Key);
        builder.Property(u => u.Key).HasColumnName("Id")
               .IsRequired();
        builder.Property(x => x.EntityName).HasMaxLength(50).IsRequired();
        builder.Property(x => x.Action).IsRequired().HasMaxLength(1);
        builder.Property(x => x.Timestamp).IsRequired();
        builder.Property(x => x.UserId).IsRequired();
        builder.Property(x => x.Values).HasColumnType("jsonb").IsRequired();
    }
}
