using Athathi.Models.ViewModels.Account;
using Microsoft.AspNetCore.Authentication;

namespace Athathi.Services.Interfaces;

// Business logic for accounts. Controllers talk to this, never to Identity directly.
public interface IAccountService
{
    // Returns a list of error messages. Empty list = success.
    Task<IReadOnlyList<string>> RegisterCustomerAsync(RegisterViewModel model);

    Task<(bool Succeeded, string? Error)> LoginAsync(LoginViewModel model);

    Task LogoutAsync();

    // Names of the external providers that are configured (for example "Google", "Facebook").
    Task<IReadOnlyList<string>> GetExternalProvidersAsync();

    // Prepares the "go to Google / Facebook" request. redirectUrl is where the provider sends the visitor back.
    AuthenticationProperties ConfigureExternalLogin(string provider, string redirectUrl);

    // Finishes the external login after the provider sent the visitor back: signs in, or creates the account.
    Task<(bool Succeeded, string? Error)> ExternalLoginAsync();

    // The customer's profile page.
    Task<CustomerProfileViewModel?> GetCustomerProfileAsync(Guid userId);
    Task<(bool Ok, string? Error)> UpdateCustomerProfileAsync(Guid userId, string fullName, string? phoneNumber,
        string? avatarUrl = null);

    // The admin's user management page.
    Task<IReadOnlyList<AdminUserItemViewModel>> ListUsersAsync(string? search);
    Task<(bool Ok, string? Error)> SetUserActiveAsync(Guid adminId, Guid userId, bool active);
}
