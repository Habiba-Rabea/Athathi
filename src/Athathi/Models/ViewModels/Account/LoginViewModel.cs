using System.ComponentModel.DataAnnotations;

namespace Athathi.Models.ViewModels.Account;

// Data coming from the login form. The ErrorMessage / Display texts are translation keys.
public class LoginViewModel
{
    [Required(ErrorMessage = "The {0} field is required."), EmailAddress(ErrorMessage = "The {0} field is not a valid e-mail address."), Display(Name = "Email")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "The {0} field is required."), DataType(DataType.Password), Display(Name = "Password")]
    public string Password { get; set; } = string.Empty;

    [Display(Name = "Keep me signed in")]
    public bool RememberMe { get; set; }
}
