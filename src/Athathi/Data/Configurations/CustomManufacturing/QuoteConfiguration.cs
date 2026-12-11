using Athathi.Models.Entities.CustomManufacturing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Athathi.Data.Configurations.CustomManufacturing;

/// <summary>
/// Database settings for the Quotes table.
/// </summary>
public class QuoteConfiguration : IEntityTypeConfiguration<Quote>
{
    public void Configure(EntityTypeBuilder<Quote> builder)
    {
        builder.ToTable("Quotes");
        builder.HasKey(e => e.Id);

        // Columns: lengths, decimal precision, enums stored as text
        builder.Property(e => e.Price).HasPrecision(18, 2);
        builder.Property(e => e.AgreedSpecifications).HasMaxLength(4000);
        builder.Property(e => e.Terms).HasMaxLength(2000);
        builder.Property(e => e.ReturnConditions).HasMaxLength(2000);
        builder.Property(e => e.Status).HasConversion<string>().HasMaxLength(30);

        // Relationships (Restrict = a parent cannot be deleted while children exist; Cascade = children go with the parent)
        builder.HasOne(e => e.CustomRequest)
            .WithMany(p => p.Quotes)
            .HasForeignKey(e => e.CustomRequestId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.VendorProfile)
            .WithMany()
            .HasForeignKey(e => e.VendorProfileId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
