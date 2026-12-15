using Athathi.Models.Entities.Shipping;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Athathi.Data.Configurations.Shipping;

public class VendorShippingRateConfiguration : IEntityTypeConfiguration<VendorShippingRate>
{
    public void Configure(EntityTypeBuilder<VendorShippingRate> builder)
    {
        builder.ToTable("VendorShippingRates");
        builder.HasKey(r => r.Id);

        builder.Property(r => r.ShippingFee).HasPrecision(18, 2).IsRequired();
        builder.Property(r => r.IsSupported).HasDefaultValue(true).IsRequired();
        builder.Property(r => r.CreatedAt).IsRequired();
        builder.Property(r => r.UpdatedAt).IsRequired();

        builder.HasIndex(r => new { r.VendorProfileId, r.GovernorateId }).IsUnique();

        builder.HasOne(r => r.VendorProfile)
            .WithMany()
            .HasForeignKey(r => r.VendorProfileId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(r => r.Governorate)
            .WithMany(g => g.VendorShippingRates)
            .HasForeignKey(r => r.GovernorateId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
