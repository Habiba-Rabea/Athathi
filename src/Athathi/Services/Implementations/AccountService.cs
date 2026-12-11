using System.Security.Claims;
using Athathi.Data;
using Athathi.Models.Entities.Identity;
using Athathi.Models.Enums;
using Athathi.Models.ViewModels.Account;
using Athathi.Services.Interfaces;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace Athathi.Services.Implementations;

public class AccountService : IAccountService
{
    private readonly UserManager<ApplicationUser> _users;
    private readonly SignInManager<ApplicationUser> _signIn;
    private readonly ApplicationDbContext _db;
    private readonly IStringLocalizer<SharedResource> _t;   // translates the messages we return

    public AccountService(UserManager<ApplicationUser> users, SignInManager<ApplicationUser> signIn, ApplicationDbContext db, IStringLocalizer<SharedResource> t)
    {
        _users = users; _signIn = signIn; _db = db; _t = t;
    }

    public async Task<IReadOnlyList<string>> RegisterCustomerAsync(RegisterViewModel model)
    {
        // 1) Create the account. Identity hashes the password for us.
        var user = new ApplicationUser
        {
            UserName = model.Email,
            Email = model.Email,
            PhoneNumber = model.PhoneNumber,
            FullName = model.FullName
        };
        var created = await _users.CreateAsync(user, model.Password);
        if (!created.Succeeded)
            return created.Errors.Select(e => e.Description).ToList();

        // 2) Give the account the Customer role and its customer profile.
        await AddCustomerDataAsync(user);

        // 3) Sign the new customer in right away.
        await _signIn.SignInAsync(user, isPersistent: false);
        return Array.Empty<string>();
    }

    public async Task<(bool Succeeded, string? Error)> LoginAsync(LoginViewModel model)
    {
        var user = await _users.FindByEmailAsync(model.Email);

        // Same message for "no such user" and "wrong password" so we do not reveal which emails exist.
        if (user is null)
            return (false, _t["Email or password is incorrect."].Value);

        if (!user.IsActive)
            return (false, _t["This account has been deactivated."].Value);

        // lockoutOnFailure: too many wrong attempts will temporarily lock the account.
        var result = await _signIn.PasswordSignInAsync(user, model.Password, model.RememberMe, lockoutOnFailure: true);
        if (result.IsLockedOut)
            return (false, _t["Too many attempts. Please try again in a few minutes."].Value);
        if (!result.Succeeded)
            return (false, _t["Email or password is incorrect."].Value);

        await MarkLoginAsync(user);
        return (true, null);
    }

    public Task LogoutAsync() => _signIn.SignOutAsync();

    // ---------- external login (Google / Facebook) ----------

    public async Task<IReadOnlyList<string>> GetExternalProvidersAsync() =>
        (await _signIn.GetExternalAuthenticationSchemesAsync()).Select(s => s.Name).ToList();

    public AuthenticationProperties ConfigureExternalLogin(string provider, string redirectUrl) =>
        _signIn.ConfigureExternalAuthenticationProperties(provider, redirectUrl);

    public async Task<(bool Succeeded, string? Error)> ExternalLoginAsync()
    {
        var failed = (false, (string?)_t["The external login failed. Please try again."].Value);

        // What the provider told us about the person (provider name, their id at the provider, email, name...).
        var info = await _signIn.GetExternalLoginInfoAsync();
        if (info is null) return failed;

        // 1) This provider account is already linked to one of our users: just sign them in.
        var linked = await _users.FindByLoginAsync(info.LoginProvider, info.ProviderKey);
        if (linked is not null)
        {
            if (!linked.IsActive) return (false, _t["This account has been deactivated."].Value);

            var result = await _signIn.ExternalLoginSignInAsync(info.LoginProvider, info.ProviderKey, isPersistent: false, bypassTwoFactor: true);
            if (result.IsLockedOut) return (false, _t["Too many attempts. Please try again in a few minutes."].Value);
            if (!result.Succeeded) return failed;

            await MarkLoginAsync(linked);
            return (true, null);
        }

        // 2) First time with this provider account: we need an email to find or create our own account.
        var email = info.Principal.FindFirstValue(ClaimTypes.Email);
        if (string.IsNullOrWhiteSpace(email))
            return (false, _t["We could not get your email from {0}. Please sign up with email and password.", info.ProviderDisplayName ?? info.LoginProvider].Value);

        var user = await _users.FindByEmailAsync(email);
        if (user is null)
        {
            // New person: create a customer account. The provider already checked the email, so it counts as confirmed.
            var name = info.Principal.FindFirstValue(ClaimTypes.Name) ?? email;
            user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = true,
                FullName = name.Length > 100 ? name[..100] : name
            };
            var created = await _users.CreateAsync(user);   // no password: they sign in through the provider
            if (!created.Succeeded) return (false, string.Join(" ", created.Errors.Select(e => e.Description)));
            await AddCustomerDataAsync(user);
        }
        else
        {
            // An account with this email already exists. We only link the provider to it when that email is confirmed;
            // otherwise someone could pre-register another person's email and keep access after that person logs in.
            if (!user.EmailConfirmed)
                return (false, _t["An account with this email already exists. Please log in with your password."].Value);
            if (!user.IsActive)
                return (false, _t["This account has been deactivated."].Value);
        }

        // 3) Remember the link (provider + provider id) so next time step 1 signs them in directly.
        var linkedNow = await _users.AddLoginAsync(user, info);
        if (!linkedNow.Succeeded) return failed;

        await _signIn.SignInAsync(user, isPersistent: false, info.LoginProvider);
        await MarkLoginAsync(user);
        return (true, null);
    }

    // ---------- customer profile ----------

    public async Task<CustomerProfileViewModel?> GetCustomerProfileAsync(Guid userId)
    {
        var user = await _users.FindByIdAsync(userId.ToString());
        if (user is null) return null;

        var profile = await _db.CustomerProfiles.AsNoTracking().FirstOrDefaultAsync(p => p.UserId == userId);
        return new CustomerProfileViewModel
        {
            FullName = user.FullName,
            Email = user.Email ?? string.Empty,
            PhoneNumber = user.PhoneNumber,
            AvatarUrl = profile?.AvatarUrl
        };
    }

    public async Task<(bool Ok, string? Error)> UpdateCustomerProfileAsync(Guid userId, string fullName,
        string? phoneNumber, string? avatarUrl = null)
    {
        if (string.IsNullOrWhiteSpace(fullName) || fullName.Trim().Length < 2)
            return (false, _t["Please write your name."].Value);

        var user = await _users.FindByIdAsync(userId.ToString());
        if (user is null) return (false, _t["The account was not found."].Value);

        user.FullName = fullName.Trim();
        user.PhoneNumber = string.IsNullOrWhiteSpace(phoneNumber) ? null : phoneNumber.Trim();

        var updated = await _users.UpdateAsync(user);
        if (!updated.Succeeded)
            return (false, string.Join(" ", updated.Errors.Select(e => e.Description)));

        var profile = await _db.CustomerProfiles.FirstOrDefaultAsync(p => p.UserId == userId);
        if (profile is null)
        {
            _db.CustomerProfiles.Add(new CustomerProfile { UserId = userId, AvatarUrl = avatarUrl });
        }
        else if (!string.IsNullOrWhiteSpace(avatarUrl))
        {
            profile.AvatarUrl = avatarUrl;
        }
        await _db.SaveChangesAsync();

        return (true, null);
    }

    // ---------- admin: user management ----------

    public async Task<IReadOnlyList<AdminUserItemViewModel>> ListUsersAsync(string? search)
    {
        var query = _db.Users.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(u =>
                u.FullName.Contains(term) ||
                (u.Email != null && u.Email.Contains(term)) ||
                (u.PhoneNumber != null && u.PhoneNumber.Contains(term)));
        }

        var users = await query.OrderByDescending(u => u.CreatedAt).Take(200).ToListAsync();

        var items = new List<AdminUserItemViewModel>(users.Count);
        foreach (var user in users)
        {
            var roles = await _users.GetRolesAsync(user);
            items.Add(new AdminUserItemViewModel
            {
                Id = user.Id,
                FullName = user.FullName,
                Email = user.Email ?? string.Empty,
                PhoneNumber = user.PhoneNumber,
                Roles = string.Join(", ", roles),
                IsActive = user.IsActive,
                CreatedAt = user.CreatedAt,
                LastLoginAt = user.LastLoginAt
            });
        }
        return items;
    }

    public async Task<(bool Ok, string? Error)> SetUserActiveAsync(Guid adminId, Guid userId, bool active)
    {
        if (adminId == userId && !active)
            return (false, _t["You cannot deactivate your own account."].Value);

        var user = await _users.FindByIdAsync(userId.ToString());
        if (user is null) return (false, _t["The account was not found."].Value);

        if (user.IsActive == active)
            return (true, null);

        user.IsActive = active;
        var updated = await _users.UpdateAsync(user);
        return updated.Succeeded
            ? (true, null)
            : (false, string.Join(" ", updated.Errors.Select(e => e.Description)));
    }

    // ---------- helpers ----------

    // Customer role + the extra customer profile row.
    private async Task AddCustomerDataAsync(ApplicationUser user)
    {
        await _users.AddToRoleAsync(user, nameof(UserRole.Customer));
        _db.CustomerProfiles.Add(new CustomerProfile { UserId = user.Id });
        await _db.SaveChangesAsync();
    }

    private async Task MarkLoginAsync(ApplicationUser user)
    {
        user.LastLoginAt = DateTime.UtcNow;
        await _users.UpdateAsync(user);
    }
}
