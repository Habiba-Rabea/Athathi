using Athathi.Models.Entities.Identity;
using Athathi.Models.Entities.ReviewsReports;
using Athathi.Models.Enums;

namespace Athathi.Models.Entities.Catalog;

/// <summary>
/// A piece of furniture a vendor sells. Price and stock live on its variants.
/// </summary>
public class Product
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public bool IsCustomizable { get; set; }   // Can the customer ask for changes?
    public ProductStatus Status { get; set; } = ProductStatus.Draft;
    public decimal AverageRating { get; set; }   // Derived: calculated from approved reviews
    public int ReviewCount { get; set; }   // Derived: number of approved reviews
    public string? ModerationNote { get; set; }   // Admin note when the product needs changes
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    // Relationships
    public Guid CategoryId { get; set; }
    public Category Category { get; set; } = null!;
    public Guid VendorProfileId { get; set; }
    public VendorProfile VendorProfile { get; set; } = null!;
    public ICollection<ProductImage> Images { get; set; } = new List<ProductImage>();
    public ICollection<ProductVariant> Variants { get; set; } = new List<ProductVariant>();
    public ICollection<Review> Reviews { get; set; } = new List<Review>();
}
