using Athathi.Models.Entities.CustomManufacturing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Athathi.Data.Configurations.CustomManufacturing;

/// <summary>
/// Database settings for the CustomRequestImages table.
/// </summary>
public class CustomRequestImageConfiguration : IEntityTypeConfiguration<CustomRequestImage>
{
    public void Configure(EntityTypeBuilder<CustomRequestImage> builder)
    {
        builder.ToTable("CustomRequestImages");
        builder.HasKey(e => e.Id);

        // Columns: lengths, decimal precision, enums stored as text
        builder.Property(e => e.ImageUrl).HasMaxLength(500);

        // Relationships (Restrict = a parent cannot be deleted while children exist; Cascade = children go with the parent)
        builder.HasOne(e => e.CustomRequest)
            .WithMany(p => p.Images)
            .HasForeignKey(e => e.CustomRequestId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
