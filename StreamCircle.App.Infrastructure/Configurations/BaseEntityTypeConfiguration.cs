using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StreamCircle.App.Domain.Abstractions;

namespace StreamCircle.App.Infrastructure.Configurations;
public class BaseEntityTypeConfiguration<T> : IEntityTypeConfiguration<T>
    where T : class, IAuditableEntity
{
    public virtual void Configure(EntityTypeBuilder<T> builder)
    {
        builder.Property(u => u.CreatedAt)
                   .IsRequired();

        builder.Property(u => u.CreatedBy)
                   .IsRequired();

        builder.Property(u => u.UpdatedAt);

        builder.Property(u => u.UpdatedBy);
    }
}
