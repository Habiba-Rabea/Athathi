namespace Athathi.Models.Entities.Shipping;

public class Governorate
{
    public int Id { get; set; }
    public string NameAr { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public string? Code { get; set; }
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;

    public ICollection<VendorShippingRate> VendorShippingRates { get; set; } = new List<VendorShippingRate>();
}
