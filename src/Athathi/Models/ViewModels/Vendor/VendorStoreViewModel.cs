using System.ComponentModel.DataAnnotations;

namespace Athathi.Models.ViewModels.Vendor;

// The "My store" form: the details customers see on the vendor's page.
public class VendorStoreViewModel
{
    private const string Req = "The {0} field is required.";
    private const string Max = "The field {0} must be a string with a maximum length of {1}.";

    [Required(ErrorMessage = Req), StringLength(150, ErrorMessage = Max), Display(Name = "Store name")]
    public string StoreName { get; set; } = string.Empty;

    [Required(ErrorMessage = Req), StringLength(2000, ErrorMessage = Max), Display(Name = "Store description")]
    public string Description { get; set; } = string.Empty;

    [Required(ErrorMessage = Req), Phone(ErrorMessage = "The {0} field is not a valid phone number."), StringLength(20, ErrorMessage = Max), Display(Name = "Store phone")]
    public string Phone { get; set; } = string.Empty;

    [Required(ErrorMessage = Req), StringLength(300, ErrorMessage = Max), Display(Name = "Store address")]
    public string Address { get; set; } = string.Empty;

    public string? LogoUrl { get; set; }   // only for showing the current logo
}
