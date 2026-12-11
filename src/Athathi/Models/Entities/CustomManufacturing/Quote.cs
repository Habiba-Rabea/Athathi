using Athathi.Models.Entities.Identity;
using Athathi.Models.Enums;

namespace Athathi.Models.Entities.CustomManufacturing;

/// <summary>
/// A vendor's price offer for a custom request.
/// </summary>
public class Quote
{
    public Guid Id { get; set; }
    public decimal Price { get; set; }
    public int EstimatedProductionDays { get; set; }
    public DateTime ValidUntil { get; set; }
    public string AgreedSpecifications { get; set; } = string.Empty;   // Exactly what the vendor promises to build
    public string? Terms { get; set; }
    public string ReturnConditions { get; set; } = string.Empty;
    public QuoteStatus Status { get; set; } = QuoteStatus.Pending;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? AcceptedAt { get; set; }

    // Relationships
    public Guid CustomRequestId { get; set; }
    public CustomRequest CustomRequest { get; set; } = null!;
    public Guid VendorProfileId { get; set; }
    public VendorProfile VendorProfile { get; set; } = null!;
}
