using Athathi.Models.Entities.ReviewsReports;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Athathi.Data.Configurations.ReviewsReports;

/// <summary>
/// Database settings for the ComplaintAttachments table.
/// </summary>
public class ComplaintAttachmentConfiguration : IEntityTypeConfiguration<ComplaintAttachment>
{
    public void Configure(EntityTypeBuilder<ComplaintAttachment> builder)
    {
        builder.ToTable("ComplaintAttachments");
        builder.HasKey(e => e.Id);

        // Columns: lengths, decimal precision, enums stored as text
        builder.Property(e => e.FileUrl).HasMaxLength(500);
        builder.Property(e => e.FileType).HasMaxLength(50);

        // Relationships (Restrict = a parent cannot be deleted while children exist; Cascade = children go with the parent)
        builder.HasOne(e => e.Complaint)
            .WithMany(p => p.Attachments)
            .HasForeignKey(e => e.ComplaintId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
