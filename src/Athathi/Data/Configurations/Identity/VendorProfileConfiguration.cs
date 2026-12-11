using Athathi.Models.Entities.Identity;
using Athathi.Models.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Athathi.Data.Configurations.Identity;

/// <summary>
/// Database settings for the VendorProfiles table: field lengths, unique store name,
/// decimal precision for commission and rating, and the one-to-one link to the user.
/// </summary>
public class VendorProfileConfiguration : IEntityTypeConfiguration<VendorProfile>
{
    public void Configure(EntityTypeBuilder<VendorProfile> builder)
    {
        builder.ToTable("VendorProfiles");
        builder.HasKey(v => v.Id);

        builder.Property(v => v.StoreName).IsRequired().HasMaxLength(150);
        builder.HasIndex(v => v.StoreName).IsUnique();   // two stores cannot share a name

        builder.Property(v => v.Description).IsRequired().HasMaxLength(2000);
        builder.Property(v => v.Phone).IsRequired().HasMaxLength(20);
        builder.Property(v => v.Address).IsRequired().HasMaxLength(300);
        builder.Property(v => v.LogoUrl).HasMaxLength(500);

        // The enum is stored as text so it is readable in the database
        builder.Property(v => v.VerificationStatus)
            .HasConversion<string>()
            .HasMaxLength(20)
            .HasDefaultValue(VendorVerificationStatus.Pending)
            .IsRequired();

        builder.Property(v => v.CommissionRate).HasPrecision(5, 2).IsRequired();
        builder.Property(v => v.AverageRating).HasPrecision(3, 2).HasDefaultValue(0m);
        builder.Property(v => v.IsActive).IsRequired().HasDefaultValue(true);
        builder.Property(v => v.CreatedAt).IsRequired();

        // Each user can own only one store
        builder.HasOne(v => v.User)
            .WithOne(u => u.VendorProfile)
            .HasForeignKey<VendorProfile>(v => v.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(v => v.UserId).IsUnique();
    }
}
