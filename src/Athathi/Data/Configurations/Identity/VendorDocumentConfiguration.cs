using Athathi.Models.Entities.Identity;
using Athathi.Models.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Athathi.Data.Configurations.Identity;

/// <summary>
/// Database settings for the VendorDocuments table and its one-to-many link to the store.
/// </summary>
public class VendorDocumentConfiguration : IEntityTypeConfiguration<VendorDocument>
{
    public void Configure(EntityTypeBuilder<VendorDocument> builder)
    {
        builder.ToTable("VendorDocuments");
        builder.HasKey(d => d.Id);

        builder.Property(d => d.DocumentType).IsRequired().HasMaxLength(30);
        builder.Property(d => d.FileUrl).IsRequired().HasMaxLength(500);
        builder.Property(d => d.FileName).IsRequired().HasMaxLength(200);

        // The status is stored as text and starts as Pending
        builder.Property(d => d.Status)
            .HasConversion<string>()
            .HasMaxLength(20)
            .HasDefaultValue(DocumentStatus.Pending)
            .IsRequired();

        builder.Property(d => d.UploadedAt).IsRequired();

        // One store has many documents
        builder.HasOne(d => d.VendorProfile)
            .WithMany(v => v.Documents)
            .HasForeignKey(d => d.VendorProfileId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(d => d.VendorProfileId);
    }
}
