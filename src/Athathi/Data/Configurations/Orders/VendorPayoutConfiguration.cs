using Athathi.Models.Entities.Orders;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Athathi.Data.Configurations.Orders;

/// <summary>
/// Database settings for the VendorPayouts table. One payout per order.
/// </summary>
public class VendorPayoutConfiguration : IEntityTypeConfiguration<VendorPayout>
{
    public void Configure(EntityTypeBuilder<VendorPayout> builder)
    {
        builder.ToTable("VendorPayouts");
        builder.HasKey(e => e.Id);

        // Columns: lengths, decimal precision, enums stored as text
        builder.Property(e => e.GrossAmount).HasPrecision(18, 2);
        builder.Property(e => e.CommissionRate).HasPrecision(5, 2);
        builder.Property(e => e.CommissionAmount).HasPrecision(18, 2);
        builder.Property(e => e.NetAmount).HasPrecision(18, 2);
        builder.Property(e => e.ItemsSubtotal).HasPrecision(18, 2);
        builder.Property(e => e.ShippingAmount).HasPrecision(18, 2);
        builder.Property(e => e.Status).HasConversion<string>().HasMaxLength(30);
        builder.Property(e => e.PayoutReference).HasMaxLength(100);

        // One payout per order. Legacy rows without an order stay allowed, but only one each.
        builder.HasIndex(e => e.OrderId).IsUnique().HasFilter("[OrderId] IS NOT NULL");

        // Relationships (Restrict = a parent cannot be deleted while children exist; Cascade = children go with the parent)
        builder.HasOne(e => e.VendorProfile)
            .WithMany()
            .HasForeignKey(e => e.VendorProfileId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.Order)
            .WithMany()
            .HasForeignKey(e => e.OrderId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
