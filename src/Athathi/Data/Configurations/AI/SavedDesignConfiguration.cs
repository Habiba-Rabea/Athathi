using Athathi.Models.Entities.AI;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Athathi.Data.Configurations.AI;

/// <summary>
/// Database settings for the SavedDesigns table.
/// </summary>
public class SavedDesignConfiguration : IEntityTypeConfiguration<SavedDesign>
{
    public void Configure(EntityTypeBuilder<SavedDesign> builder)
    {
        builder.ToTable("SavedDesigns");
        builder.HasKey(e => e.Id);

        // Columns: lengths, decimal precision, enums stored as text
        builder.Property(e => e.Name).HasMaxLength(100);

        // Relationships (Restrict = a parent cannot be deleted while children exist; Cascade = children go with the parent)
        builder.HasOne(e => e.User)
            .WithMany()
            .HasForeignKey(e => e.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.DesignGeneration)
            .WithMany(p => p.SavedDesigns)
            .HasForeignKey(e => e.DesignGenerationId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
