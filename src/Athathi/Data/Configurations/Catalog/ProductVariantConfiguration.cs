using Athathi.Models.Entities.Catalog;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Athathi.Data.Configurations.Catalog;

/// <summary>
/// Database settings for the ProductVariants table.
/// </summary>
public class ProductVariantConfiguration : IEntityTypeConfiguration<ProductVariant>
{
    public void Configure(EntityTypeBuilder<ProductVariant> builder)
    {
        builder.ToTable("ProductVariants");
        builder.HasKey(e => e.Id);

        // Columns: lengths, decimal precision, enums stored as text
        builder.Property(e => e.Sku).HasMaxLength(50);
        builder.Property(e => e.ColorName).HasMaxLength(50);
        builder.Property(e => e.ColorHex).HasMaxLength(7).IsFixedLength();
        builder.Property(e => e.Width).HasPrecision(10, 2);
        builder.Property(e => e.Height).HasPrecision(10, 2);
        builder.Property(e => e.Price).HasPrecision(18, 2);

        // Unique values and indexes
        builder.HasIndex(e => e.Sku).IsUnique();

        // Relationships (Restrict = a parent cannot be deleted while children exist; Cascade = children go with the parent)
        builder.HasOne(e => e.Product)
            .WithMany(p => p.Variants)
            .HasForeignKey(e => e.ProductId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
