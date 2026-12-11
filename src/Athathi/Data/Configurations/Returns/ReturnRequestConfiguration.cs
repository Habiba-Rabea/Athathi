using Athathi.Models.Entities.Returns;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Athathi.Data.Configurations.Returns;

/// <summary>
/// Database settings for the ReturnRequests table.
/// </summary>
public class ReturnRequestConfiguration : IEntityTypeConfiguration<ReturnRequest>
{
    public void Configure(EntityTypeBuilder<ReturnRequest> builder)
    {
        builder.ToTable("ReturnRequests");
        builder.HasKey(e => e.Id);

        // Columns: lengths, decimal precision, enums stored as text
        builder.Property(e => e.Reason).HasMaxLength(50);
        builder.Property(e => e.Description).HasMaxLength(2000);
        builder.Property(e => e.Status).HasConversion<string>().HasMaxLength(30);
        builder.Property(e => e.VendorResponse).HasMaxLength(1000);
        builder.Property(e => e.ProposedResolution).HasConversion<string>().HasMaxLength(30);
        builder.Property(e => e.AdminDecision).HasMaxLength(1000);
        builder.Property(e => e.FinalResolution).HasConversion<string>().HasMaxLength(30);

        // Relationships (Restrict = a parent cannot be deleted while children exist; Cascade = children go with the parent)
        builder.HasOne(e => e.Order)
            .WithMany(p => p.ReturnRequests)
            .HasForeignKey(e => e.OrderId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
