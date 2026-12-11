using System.ComponentModel.DataAnnotations;

namespace Athathi.Models.ViewModels.Account;

// "Reset password" form: opened from the email link, which carries the email and a one-time token.
public class ResetPasswordViewModel
{
    [Required, EmailAddress]
    public string Email { get; set; } = string.Empty;

    [Required]
    public string Token { get; set; } = string.Empty;

    [Required(ErrorMessage = "The {0} field is required."), StringLength(100, MinimumLength = 8, ErrorMessage = "The field {0} must be a string with a minimum length of {2} and a maximum length of {1}."), DataType(DataType.Password), Display(Name = "Password")]
    public string NewPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "The {0} field is required."), DataType(DataType.Password), Compare(nameof(NewPassword), ErrorMessage = "Passwords do not match."), Display(Name = "Confirm password")]
    public string ConfirmPassword { get; set; } = string.Empty;
}
