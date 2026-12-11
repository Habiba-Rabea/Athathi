using Athathi.Models.Entities.Orders;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Athathi.Data.Configurations.Orders;

/// <summary>
/// Database settings for the Payments table.
/// </summary>
public class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> builder)
    {
        builder.ToTable("Payments");
        builder.HasKey(e => e.Id);

        // Columns: lengths, decimal precision, enums stored as text
        builder.Property(e => e.Amount).HasPrecision(18, 2);
        builder.Property(e => e.Currency).HasMaxLength(3).IsFixedLength();
        builder.Property(e => e.PaymentMethod).HasConversion<string>().HasMaxLength(30);
        builder.Property(e => e.PaymentStatus).HasConversion<string>().HasMaxLength(30);
        builder.Property(e => e.IdempotencyKey).HasMaxLength(64);
        builder.Property(e => e.GatewayTransactionId).HasMaxLength(100);
        builder.Property(e => e.GatewayReference).HasMaxLength(100);
        builder.Property(e => e.FailureReason).HasMaxLength(300);

        // Unique values and indexes
        builder.HasIndex(e => e.IdempotencyKey).IsUnique();
        // NOT unique: when one checkout creates several orders (one per vendor) the customer pays ONCE,
        // so every payment of that checkout shares the same Paymob transaction id.
        builder.HasIndex(e => e.GatewayTransactionId).HasFilter("[GatewayTransactionId] IS NOT NULL");
        builder.HasIndex(e => e.GatewayReference).HasFilter("[GatewayReference] IS NOT NULL");

        // Relationships (Restrict = a parent cannot be deleted while children exist; Cascade = children go with the parent)
        builder.HasOne(e => e.Order)
            .WithOne(p => p.Payment)
            .HasForeignKey<Payment>(e => e.OrderId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
