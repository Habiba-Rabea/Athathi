namespace Athathi.Models.Entities.Identity;

/// <summary>
/// A delivery address saved by a user. One user can have many addresses.
/// </summary>
public class Address
{
    public Guid Id { get; set; }
    public string Street { get; set; } = string.Empty;
    public string BuildingNumber { get; set; } = string.Empty;
    public string? ApartmentNumber { get; set; }
    public string Area { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public bool IsDefault { get; set; }

    // Derived/composite: built from the other fields, not stored in the database
    public string FullAddress => string.Join(", ", new[]
    {
        Street,
        $"Bldg {BuildingNumber}",
        string.IsNullOrWhiteSpace(ApartmentNumber) ? null : $"Apt {ApartmentNumber}",
        Area,
        City
    }.Where(part => !string.IsNullOrWhiteSpace(part)));

    // The owner of the address
    public Guid UserId { get; set; }
    public ApplicationUser User { get; set; } = null!;
}
