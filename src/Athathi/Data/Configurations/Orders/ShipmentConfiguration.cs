using Athathi.Models.Entities.Orders;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Athathi.Data.Configurations.Orders;

/// <summary>
/// Database settings for the Shipments table.
/// </summary>
public class ShipmentConfiguration : IEntityTypeConfiguration<Shipment>
{
    public void Configure(EntityTypeBuilder<Shipment> builder)
    {
        builder.ToTable("Shipments");
        builder.HasKey(e => e.Id);

        // Columns: lengths, decimal precision, enums stored as text
        builder.Property(e => e.ShippingCompany).HasMaxLength(100);
        builder.Property(e => e.TrackingNumber).HasMaxLength(100);
        builder.Property(e => e.DriverName).HasMaxLength(100);
        builder.Property(e => e.DriverPhone).HasMaxLength(20);
        builder.Property(e => e.ShippingCost).HasPrecision(18, 2);
        builder.Property(e => e.ShippingStatus).HasConversion<string>().HasMaxLength(30);
        builder.Property(e => e.Notes).HasMaxLength(500);

        // Relationships (Restrict = a parent cannot be deleted while children exist; Cascade = children go with the parent)
        builder.HasOne(e => e.Order)
            .WithOne(p => p.Shipment)
            .HasForeignKey<Shipment>(e => e.OrderId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
