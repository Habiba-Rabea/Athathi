using Athathi.Models.Entities.Orders;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Athathi.Data.Configurations.Orders;

/// <summary>
/// Database settings for the OrderItems table.
/// </summary>
public class OrderItemConfiguration : IEntityTypeConfiguration<OrderItem>
{
    public void Configure(EntityTypeBuilder<OrderItem> builder)
    {
        builder.ToTable("OrderItems");
        builder.HasKey(e => e.Id);

        // Columns: lengths, decimal precision, enums stored as text
        builder.Property(e => e.ItemType).HasMaxLength(30);
        builder.Property(e => e.ProductNameSnapshot).HasMaxLength(200);
        builder.Property(e => e.VariantSnapshot).HasMaxLength(300);
        builder.Property(e => e.UnitPrice).HasPrecision(18, 2);

        // Relationships (Restrict = a parent cannot be deleted while children exist; Cascade = children go with the parent)
        builder.HasOne(e => e.Order)
            .WithMany(p => p.Items)
            .HasForeignKey(e => e.OrderId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.ProductVariant)
            .WithMany(p => p.OrderItems)
            .HasForeignKey(e => e.ProductVariantId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
