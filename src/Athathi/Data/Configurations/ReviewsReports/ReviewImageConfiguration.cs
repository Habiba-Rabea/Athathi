using Athathi.Models.Entities.ReviewsReports;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Athathi.Data.Configurations.ReviewsReports;

/// <summary>
/// Database settings for the ReviewImages table.
/// </summary>
public class ReviewImageConfiguration : IEntityTypeConfiguration<ReviewImage>
{
    public void Configure(EntityTypeBuilder<ReviewImage> builder)
    {
        builder.ToTable("ReviewImages");
        builder.HasKey(e => e.Id);

        // Columns: lengths, decimal precision, enums stored as text
        builder.Property(e => e.ImageUrl).HasMaxLength(500);

        // Relationships (Restrict = a parent cannot be deleted while children exist; Cascade = children go with the parent)
        builder.HasOne(e => e.Review)
            .WithMany(p => p.Images)
            .HasForeignKey(e => e.ReviewId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
