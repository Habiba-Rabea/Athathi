using Athathi.Models.Entities.Shipping;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Athathi.Data.Configurations.Shipping;

public class GovernorateConfiguration : IEntityTypeConfiguration<Governorate>
{
    public void Configure(EntityTypeBuilder<Governorate> builder)
    {
        builder.ToTable("Governorates");
        builder.HasKey(g => g.Id);

        builder.Property(g => g.NameAr).IsRequired().HasMaxLength(100);
        builder.Property(g => g.NameEn).IsRequired().HasMaxLength(100);
        builder.Property(g => g.Code).HasMaxLength(20);
        builder.Property(g => g.IsActive).HasDefaultValue(true);

        builder.HasIndex(g => g.NameAr).IsUnique();
        builder.HasIndex(g => g.SortOrder);
    }
}
