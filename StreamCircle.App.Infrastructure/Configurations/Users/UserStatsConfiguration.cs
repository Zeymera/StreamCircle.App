using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StreamCircle.App.Domain.Users;

namespace StreamCircle.App.Infrastructure.Configurations.Users;

internal sealed class UserStatsConfiguration : IEntityTypeConfiguration<UserStats>
{
    public void Configure(EntityTypeBuilder<UserStats> builder)
    {
        builder.ToTable("UserStats");

        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).UseIdentityColumn();

        builder.HasIndex(s => s.UserId).IsUnique();

        builder.Property(s => s.TotalEvents).IsRequired().HasDefaultValue(0);
        builder.Property(s => s.TotalFiles).IsRequired().HasDefaultValue(0);
        builder.Property(s => s.TotalUploadCount).IsRequired().HasDefaultValue(0L);
        builder.Property(s => s.TotalDownloadCount).IsRequired().HasDefaultValue(0L);
        builder.Property(s => s.TotalDeletedFiles).IsRequired().HasDefaultValue(0);
        builder.Property(s => s.TotalDeletedImages).IsRequired().HasDefaultValue(0);
        builder.Property(s => s.TotalDeletedVideos).IsRequired().HasDefaultValue(0);
        builder.Property(s => s.LastUpdatedAt).IsRequired();

        builder.HasOne(s => s.User)
            .WithOne()
            .HasForeignKey<UserStats>(s => s.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
