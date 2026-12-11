using Athathi.Models.Entities.Orders;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Athathi.Data.Configurations.Orders;

/// <summary>
/// Database settings for the Refunds table.
/// </summary>
public class RefundConfiguration : IEntityTypeConfiguration<Refund>
{
    public void Configure(EntityTypeBuilder<Refund> builder)
    {
        builder.ToTable("Refunds");
        builder.HasKey(e => e.Id);

        // Columns: lengths, decimal precision, enums stored as text
        builder.Property(e => e.Amount).HasPrecision(18, 2);
        builder.Property(e => e.RefundStatus).HasConversion<string>().HasMaxLength(30);
        builder.Property(e => e.GatewayRefundReference).HasMaxLength(100);
        builder.Property(e => e.Reason).HasMaxLength(500);

        // Relationships (Restrict = a parent cannot be deleted while children exist; Cascade = children go with the parent)
        builder.HasOne(e => e.ReturnRequest)
            .WithMany(p => p.Refunds)
            .HasForeignKey(e => e.ReturnRequestId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
