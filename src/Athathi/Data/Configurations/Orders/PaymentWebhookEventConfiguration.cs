using Athathi.Models.Entities.Orders;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Athathi.Data.Configurations.Orders;

/// <summary>
/// Database settings for the PaymentWebhookEvents table.
/// </summary>
public class PaymentWebhookEventConfiguration : IEntityTypeConfiguration<PaymentWebhookEvent>
{
    public void Configure(EntityTypeBuilder<PaymentWebhookEvent> builder)
    {
        builder.ToTable("PaymentWebhookEvents");
        builder.HasKey(e => e.Id);

        // Columns: lengths, decimal precision, enums stored as text
        builder.Property(e => e.GatewayEventId).HasMaxLength(100);
        builder.Property(e => e.EventType).HasMaxLength(100);
        builder.Property(e => e.PayloadReference).HasMaxLength(500);
        builder.Property(e => e.ProcessingStatus).HasMaxLength(30);

        // Unique values and indexes
        builder.HasIndex(e => e.GatewayEventId).IsUnique();

        // Relationships (Restrict = a parent cannot be deleted while children exist; Cascade = children go with the parent)
        builder.HasOne(e => e.Payment)
            .WithMany(p => p.WebhookEvents)
            .HasForeignKey(e => e.PaymentId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
