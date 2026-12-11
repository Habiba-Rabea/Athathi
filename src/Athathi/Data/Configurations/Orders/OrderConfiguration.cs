using Athathi.Models.Entities.Orders;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Athathi.Data.Configurations.Orders;

/// <summary>
/// Database settings for the Orders table.
/// </summary>
public class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.ToTable("Orders");
        builder.HasKey(e => e.Id);

        // Columns: lengths, decimal precision, enums stored as text
        builder.Property(e => e.OrderNumber).HasMaxLength(20);
        builder.Property(e => e.RecipientName).HasMaxLength(100);
        builder.Property(e => e.RecipientPhone).HasMaxLength(20);
        builder.Property(e => e.ShippingCity).HasMaxLength(100);
        builder.Property(e => e.ShippingArea).HasMaxLength(100);
        builder.Property(e => e.ShippingStreet).HasMaxLength(200);
        builder.Property(e => e.ShippingBuilding).HasMaxLength(20);
        builder.Property(e => e.ShippingApartment).HasMaxLength(20);
        builder.Property(e => e.ShippingDetails).HasMaxLength(500);
        builder.Property(e => e.ShippingCost).HasPrecision(18, 2);
        builder.Property(e => e.Currency).HasMaxLength(3).IsFixedLength();
        builder.Property(e => e.OrderStatus).HasConversion<string>().HasMaxLength(30);
        builder.Property(e => e.DeliveryConfirmationType).HasMaxLength(30);
        builder.Property(e => e.CancellationReason).HasMaxLength(500);

        // Unique values and indexes
        builder.HasIndex(e => e.OrderNumber).IsUnique();
        builder.HasIndex(e => e.CheckoutGroupId);

        // Relationships (Restrict = a parent cannot be deleted while children exist; Cascade = children go with the parent)
        builder.HasOne(e => e.Customer)
            .WithMany()
            .HasForeignKey(e => e.CustomerId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.VendorProfile)
            .WithMany()
            .HasForeignKey(e => e.VendorProfileId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
