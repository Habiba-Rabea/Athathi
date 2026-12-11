using Athathi.Models.Entities.Returns;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Athathi.Data.Configurations.Returns;

/// <summary>
/// Database settings for the ReturnStatusHistories table.
/// </summary>
public class ReturnStatusHistoryConfiguration : IEntityTypeConfiguration<ReturnStatusHistory>
{
    public void Configure(EntityTypeBuilder<ReturnStatusHistory> builder)
    {
        builder.ToTable("ReturnStatusHistories");
        builder.HasKey(e => e.Id);

        // Columns: lengths, decimal precision, enums stored as text
        builder.Property(e => e.OldStatus).HasConversion<string>().HasMaxLength(30);
        builder.Property(e => e.NewStatus).HasConversion<string>().HasMaxLength(30);
        builder.Property(e => e.Notes).HasMaxLength(500);

        // Relationships (Restrict = a parent cannot be deleted while children exist; Cascade = children go with the parent)
        builder.HasOne(e => e.ReturnRequest)
            .WithMany(p => p.StatusHistory)
            .HasForeignKey(e => e.ReturnRequestId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
