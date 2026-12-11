using System.ComponentModel.DataAnnotations;

namespace Athathi.Models.ViewModels.Account;

// "Forgot password" form: the customer types the email and we send a reset link.
public class ForgotPasswordViewModel
{
    [Required(ErrorMessage = "The {0} field is required."), EmailAddress(ErrorMessage = "The {0} field is not a valid e-mail address."), Display(Name = "Email")]
    public string Email { get; set; } = string.Empty;
}
