using Athathi.Models.Entities.Identity;

namespace Athathi.Models.Entities.Shipping;

public class VendorShippingRate
{
    public Guid Id { get; set; }
    public Guid VendorProfileId { get; set; }
    public int GovernorateId { get; set; }

    public decimal ShippingFee { get; set; }
    public int? EstimatedDays { get; set; }
    public bool IsSupported { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public VendorProfile VendorProfile { get; set; } = null!;
    public Governorate Governorate { get; set; } = null!;
}
