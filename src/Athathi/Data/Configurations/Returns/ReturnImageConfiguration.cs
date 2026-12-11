using Athathi.Models.Entities.Returns;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Athathi.Data.Configurations.Returns;

/// <summary>
/// Database settings for the ReturnImages table.
/// </summary>
public class ReturnImageConfiguration : IEntityTypeConfiguration<ReturnImage>
{
    public void Configure(EntityTypeBuilder<ReturnImage> builder)
    {
        builder.ToTable("ReturnImages");
        builder.HasKey(e => e.Id);

        // Columns: lengths, decimal precision, enums stored as text
        builder.Property(e => e.ImageUrl).HasMaxLength(500);

        // Relationships (Restrict = a parent cannot be deleted while children exist; Cascade = children go with the parent)
        builder.HasOne(e => e.ReturnRequest)
            .WithMany(p => p.Images)
            .HasForeignKey(e => e.ReturnRequestId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
