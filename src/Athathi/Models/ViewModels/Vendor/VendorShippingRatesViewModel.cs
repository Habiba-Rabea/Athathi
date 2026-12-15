using System.ComponentModel.DataAnnotations;

namespace Athathi.Models.ViewModels.Vendor;

public class VendorShippingRatesViewModel
{
    public List<GovernorateShippingRateRowViewModel> Rates { get; set; } = new();
}

public class GovernorateShippingRateRowViewModel
{
    public int GovernorateId { get; set; }
    public string GovernorateName { get; set; } = string.Empty;

    [Range(0, 1000000, ErrorMessage = "Shipping price must be 0 or greater.")]
    [Display(Name = "Shipping price")]
    public decimal Price { get; set; }

    [Display(Name = "Available")]
    public bool IsEnabled { get; set; } = true;

    [Range(0, 365, ErrorMessage = "Estimated days must be between 0 and 365.")]
    [Display(Name = "Estimated days")]
    public int? EstimatedDays { get; set; }
}
