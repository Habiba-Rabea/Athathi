using Microsoft.AspNetCore.Identity;

namespace Athathi.Models.Entities.Identity;

/// <summary>
/// The account of any person using the platform (Customer, Vendor or Admin).
/// It inherits from IdentityUser, so Id, Email, PhoneNumber, PasswordHash and SecurityStamp come for free.
/// </summary>
public class ApplicationUser : IdentityUser<Guid>
{
    public string FullName { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public bool IsActive { get; set; } = true;
    public DateTime? LastLoginAt { get; set; }

    // Relationships
    public CustomerProfile? CustomerProfile { get; set; }   // only set when the user is a customer
    public VendorProfile? VendorProfile { get; set; }       // only set when the user is a vendor
    public ICollection<Address> Addresses { get; set; } = new List<Address>();
}
