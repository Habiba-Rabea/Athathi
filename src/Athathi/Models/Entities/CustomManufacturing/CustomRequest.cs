using Athathi.Models.Entities.Identity;
using Athathi.Models.Enums;

namespace Athathi.Models.Entities.CustomManufacturing;

/// <summary>
/// A customer's request for a piece made to order.
/// </summary>
public class CustomRequest
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public decimal Width { get; set; }   // Dimensions (composite): width in cm
    public decimal Height { get; set; }   // Dimensions (composite): height in cm
    public string? Material { get; set; }
    public string? PreferredColor { get; set; }
    public decimal? BudgetMin { get; set; }
    public decimal? BudgetMax { get; set; }
    public DateTime? RequiredDate { get; set; }
    public string DeliveryCity { get; set; } = string.Empty;
    public string? DeliveryArea { get; set; }
    public CustomRequestStatus Status { get; set; } = CustomRequestStatus.Open;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ClosedAt { get; set; }

    // Relationships
    public Guid UserId { get; set; }
    public ApplicationUser User { get; set; } = null!;
    public ICollection<CustomRequestImage> Images { get; set; } = new List<CustomRequestImage>();
    public ICollection<Quote> Quotes { get; set; } = new List<Quote>();
}
