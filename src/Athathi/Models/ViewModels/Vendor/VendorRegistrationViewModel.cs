using System.ComponentModel.DataAnnotations;

namespace Athathi.Models.ViewModels.Vendor;

// Vendor sign-up form: the person's account plus the store details. The new store starts as Pending verification.
// The ErrorMessage / Display texts are translation keys (English text = key).
public class VendorRegistrationViewModel
{
    private const string Req = "The {0} field is required.";
    private const string Max = "The field {0} must be a string with a maximum length of {1}.";

    [Required(ErrorMessage = Req), StringLength(100, ErrorMessage = Max), Display(Name = "Full name")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = Req), EmailAddress(ErrorMessage = "The {0} field is not a valid e-mail address."), StringLength(256, ErrorMessage = Max), Display(Name = "Email")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = Req), StringLength(100, MinimumLength = 8, ErrorMessage = "The field {0} must be a string with a minimum length of {2} and a maximum length of {1}."), DataType(DataType.Password), Display(Name = "Password")]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage = Req), DataType(DataType.Password), Compare(nameof(Password), ErrorMessage = "Passwords do not match."), Display(Name = "Confirm password")]
    public string ConfirmPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = Req), StringLength(150, ErrorMessage = Max), Display(Name = "Store name")]
    public string StoreName { get; set; } = string.Empty;

    [Required(ErrorMessage = Req), StringLength(2000, ErrorMessage = Max), Display(Name = "Store description")]
    public string StoreDescription { get; set; } = string.Empty;

    [Required(ErrorMessage = Req), Phone(ErrorMessage = "The {0} field is not a valid phone number."), StringLength(20, ErrorMessage = Max), Display(Name = "Store phone")]
    public string StorePhone { get; set; } = string.Empty;

    [Required(ErrorMessage = Req), StringLength(300, ErrorMessage = Max), Display(Name = "Store address")]
    public string StoreAddress { get; set; } = string.Empty;
}
