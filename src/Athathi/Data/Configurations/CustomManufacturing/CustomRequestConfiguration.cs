using Athathi.Models.Entities.CustomManufacturing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Athathi.Data.Configurations.CustomManufacturing;

/// <summary>
/// Database settings for the CustomRequests table.
/// </summary>
public class CustomRequestConfiguration : IEntityTypeConfiguration<CustomRequest>
{
    public void Configure(EntityTypeBuilder<CustomRequest> builder)
    {
        builder.ToTable("CustomRequests");
        builder.HasKey(e => e.Id);

        // Columns: lengths, decimal precision, enums stored as text
        builder.Property(e => e.Title).HasMaxLength(150);
        builder.Property(e => e.Description).HasMaxLength(4000);
        builder.Property(e => e.Width).HasPrecision(10, 2);
        builder.Property(e => e.Height).HasPrecision(10, 2);
        builder.Property(e => e.Material).HasMaxLength(100);
        builder.Property(e => e.PreferredColor).HasMaxLength(50);
        builder.Property(e => e.BudgetMin).HasPrecision(18, 2);
        builder.Property(e => e.BudgetMax).HasPrecision(18, 2);
        builder.Property(e => e.DeliveryCity).HasMaxLength(100);
        builder.Property(e => e.DeliveryArea).HasMaxLength(100);
        builder.Property(e => e.Status).HasConversion<string>().HasMaxLength(30);

        // Relationships (Restrict = a parent cannot be deleted while children exist; Cascade = children go with the parent)
        builder.HasOne(e => e.User)
            .WithMany()
            .HasForeignKey(e => e.UserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
