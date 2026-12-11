using Athathi.Models.Entities.Communication;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Athathi.Data.Configurations.Communication;

/// <summary>
/// Database settings for the Messages table.
/// </summary>
public class MessageConfiguration : IEntityTypeConfiguration<Message>
{
    public void Configure(EntityTypeBuilder<Message> builder)
    {
        builder.ToTable("Messages");
        builder.HasKey(e => e.Id);

        // Columns: lengths, decimal precision, enums stored as text
        builder.Property(e => e.Content).HasMaxLength(2000);

        // Unique values and indexes
        builder.HasIndex(e => new { e.ConversationId, e.SentAt });

        // Relationships (Restrict = a parent cannot be deleted while children exist; Cascade = children go with the parent)
        builder.HasOne(e => e.Conversation)
            .WithMany(p => p.Messages)
            .HasForeignKey(e => e.ConversationId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(e => e.Sender)
            .WithMany()
            .HasForeignKey(e => e.SenderId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
