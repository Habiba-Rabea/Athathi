using Athathi.Models.Entities.Communication;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Athathi.Data.Configurations.Communication;

/// <summary>
/// Database settings for the MessageAttachments table.
/// </summary>
public class MessageAttachmentConfiguration : IEntityTypeConfiguration<MessageAttachment>
{
    public void Configure(EntityTypeBuilder<MessageAttachment> builder)
    {
        builder.ToTable("MessageAttachments");
        builder.HasKey(e => e.Id);

        // Columns: lengths, decimal precision, enums stored as text
        builder.Property(e => e.FileUrl).HasMaxLength(500);
        builder.Property(e => e.FileType).HasMaxLength(50);

        // Relationships (Restrict = a parent cannot be deleted while children exist; Cascade = children go with the parent)
        builder.HasOne(e => e.Message)
            .WithMany(p => p.Attachments)
            .HasForeignKey(e => e.MessageId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
