using Athathi.Models.Entities.System;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Athathi.Data.Configurations.System;

/// <summary>
/// Database settings for the Notifications table.
/// </summary>
public class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.ToTable("Notifications");
        builder.HasKey(e => e.Id);

        // Columns: lengths, decimal precision, enums stored as text
        builder.Property(e => e.Title).HasMaxLength(150);
        builder.Property(e => e.Message).HasMaxLength(500);
        builder.Property(e => e.NotificationType).HasConversion<string>().HasMaxLength(30);
        builder.Property(e => e.RelatedEntityType).HasMaxLength(50);

        // Unique values and indexes
        builder.HasIndex(e => new { e.UserId, e.CreatedAt });

        // Relationships (Restrict = a parent cannot be deleted while children exist; Cascade = children go with the parent)
        builder.HasOne(e => e.User)
            .WithMany()
            .HasForeignKey(e => e.UserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
