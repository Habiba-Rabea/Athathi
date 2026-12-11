using Athathi.Models.Entities.AI;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Athathi.Data.Configurations.AI;

/// <summary>
/// Database settings for the DesignGenerations table.
/// </summary>
public class DesignGenerationConfiguration : IEntityTypeConfiguration<DesignGeneration>
{
    public void Configure(EntityTypeBuilder<DesignGeneration> builder)
    {
        builder.ToTable("DesignGenerations");
        builder.HasKey(e => e.Id);

        // Columns: lengths, decimal precision, enums stored as text
        builder.Property(e => e.InputImageUrl).HasMaxLength(500);
        builder.Property(e => e.OutputImageUrl).HasMaxLength(500);
        builder.Property(e => e.SelectedColorName).HasMaxLength(50);
        builder.Property(e => e.ColorHex).HasMaxLength(7).IsFixedLength();
        builder.Property(e => e.Status).HasConversion<string>().HasMaxLength(30);
        builder.Property(e => e.ErrorMessage).HasMaxLength(500);

        // Relationships (Restrict = a parent cannot be deleted while children exist; Cascade = children go with the parent)
        builder.HasOne(e => e.User)
            .WithMany()
            .HasForeignKey(e => e.UserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
