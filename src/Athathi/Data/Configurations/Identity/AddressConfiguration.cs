using Athathi.Models.Entities.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Athathi.Data.Configurations.Identity;

/// <summary>
/// Database settings for the Addresses table and its one-to-many link to the user.
/// </summary>
public class AddressConfiguration : IEntityTypeConfiguration<Address>
{
    public void Configure(EntityTypeBuilder<Address> builder)
    {
        builder.ToTable("Addresses");
        builder.HasKey(a => a.Id);

        builder.Property(a => a.Street).IsRequired().HasMaxLength(200);
        builder.Property(a => a.BuildingNumber).IsRequired().HasMaxLength(20);
        builder.Property(a => a.ApartmentNumber).HasMaxLength(20);   // optional
        builder.Property(a => a.City).IsRequired().HasMaxLength(100);
        builder.Property(a => a.Area).IsRequired().HasMaxLength(100);
        builder.Property(a => a.IsDefault).IsRequired().HasDefaultValue(false);

        // FullAddress is calculated in code, so it gets no column
        builder.Ignore(a => a.FullAddress);

        // One user has many addresses
        builder.HasOne(a => a.User)
            .WithMany(u => u.Addresses)
            .HasForeignKey(a => a.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(a => a.UserId);
    }
}
