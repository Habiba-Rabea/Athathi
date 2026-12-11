using Athathi.Models.Entities.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Athathi.Data.Configurations.Identity;

/// <summary>
/// Database settings for the VendorVerificationReviews table and its one-to-many link to the store.
/// </summary>
public class VendorVerificationReviewConfiguration : IEntityTypeConfiguration<VendorVerificationReview>
{
    public void Configure(EntityTypeBuilder<VendorVerificationReview> builder)
    {
        builder.ToTable("VendorVerificationReviews");
        builder.HasKey(r => r.Id);

        // The decision is stored as text (Approved / Rejected)
        builder.Property(r => r.Decision)
            .HasConversion<string>()
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(r => r.Notes).HasMaxLength(1000);   // optional
        builder.Property(r => r.ReviewedAt).IsRequired();

        // A store can be reviewed more than once
        builder.HasOne(r => r.VendorProfile)
            .WithMany(v => v.VerificationReviews)
            .HasForeignKey(r => r.VendorProfileId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(r => r.VendorProfileId);
    }
}
