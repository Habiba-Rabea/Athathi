using Athathi.Models.Entities.Identity;
using Athathi.Models.Enums;
using Athathi.Models.ViewModels.Account;
using Athathi.Models.ViewModels.Vendor;
using Athathi.Services.Interfaces;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;

namespace Athathi.Controllers;

public class AccountController : Controller
{
    private readonly IAccountService _accounts;
    private readonly IVendorService _vendors;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IStringLocalizer<SharedResource> _t;

    public AccountController(
    IAccountService accounts,
    IVendorService vendors,
    UserManager<ApplicationUser> userManager,
    IStringLocalizer<SharedResource> t)
    {
        _accounts = accounts;
        _vendors = vendors;
        _userManager = userManager;
        _t = t;
    }

    [HttpGet]
    public async Task<IActionResult> Login(string? returnUrl = null)
    {
        ViewData["ReturnUrl"] = returnUrl;   // remember where the user wanted to go
        await LoadProvidersAsync();
        return View();
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model, string? returnUrl = null)
    {
        ViewData["ReturnUrl"] = returnUrl;
        if (!ModelState.IsValid) { await LoadProvidersAsync(); return View(model); }

        var (ok, error) = await _accounts.LoginAsync(model);
        if (!ok)
        {
            ModelState.AddModelError(string.Empty, error!);
            await LoadProvidersAsync();
            return View(model);
        }

        return await RedirectAfterLoginAsync(model.Email, returnUrl);
    }

    [HttpGet]
    public async Task<IActionResult> Register()
    {
        await LoadProvidersAsync();
        return View();
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        if (!ModelState.IsValid) { await LoadProvidersAsync(); return View(model); }

        var errors = await _accounts.RegisterCustomerAsync(model);
        if (errors.Count > 0)
        {
            foreach (var e in errors) ModelState.AddModelError(string.Empty, e);
            await LoadProvidersAsync();
            return View(model);
        }
        return RedirectToAction("Index", "Home");
    }

    // Vendor registration: an account plus a store that waits for the admin's verification.
    [HttpGet]
    public IActionResult RegisterVendor() => View();

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RegisterVendor(VendorRegistrationViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        var errors = await _vendors.RegisterVendorAsync(model);
        if (errors.Count > 0)
        {
            foreach (var e in errors) ModelState.AddModelError(string.Empty, e);
            return View(model);
        }
        return RedirectToAction("Index", "Documents", new { area = "Vendor" });
    }

    // Step 1 of "Continue with Google / Facebook": send the visitor to the provider.
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ExternalLogin(string provider, string? returnUrl = null)
    {
        var providers = await _accounts.GetExternalProvidersAsync();
        if (!providers.Contains(provider)) return BadRequest();

        var callback = Url.Action(nameof(ExternalLoginCallback), "Account", new { returnUrl });
        return Challenge(_accounts.ConfigureExternalLogin(provider, callback!), provider);
    }

    [HttpGet]
    public async Task<IActionResult> ExternalLoginCallback(string? returnUrl = null, string? remoteError = null)
    {
        if (!string.IsNullOrEmpty(remoteError))
        {
            TempData["ExternalError"] = _t["The external login failed. Please try again."].Value;
            return RedirectToAction(nameof(Login), new { returnUrl });
        }

        var (ok, error) = await _accounts.ExternalLoginAsync();
        if (!ok)
        {
            TempData["ExternalError"] = error;
            return RedirectToAction(nameof(Login), new { returnUrl });
        }

        var currentUser = await _userManager.GetUserAsync(User);
        return await RedirectAfterLoginAsync(currentUser?.Email, returnUrl);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await _accounts.LogoutAsync();
        Response.Cookies.Delete("athathi_cart", new CookieOptions { Path = "/" });
        return RedirectToAction("Index", "Home");
    }
    public IActionResult AccessDenied() => View();
    private async Task<IActionResult> RedirectAfterLoginAsync(string? email, string? returnUrl)
    {
        if (Url.IsLocalUrl(returnUrl))
            return LocalRedirect(returnUrl!);

        if (!string.IsNullOrWhiteSpace(email))
        {
            var user = await _userManager.FindByEmailAsync(email);
            if (user is not null)
            {
                if (await _userManager.IsInRoleAsync(user, nameof(UserRole.Admin)))
                    return RedirectToAction("Index", "Dashboard", new { area = "Admin" });

                if (await _userManager.IsInRoleAsync(user, nameof(UserRole.Vendor)))
                    return RedirectToAction("Index", "Dashboard", new { area = "Vendor" });
            }
        }

        return RedirectToAction("Index", "Home");
    }
    private async Task LoadProvidersAsync() => ViewData["Providers"] = await _accounts.GetExternalProvidersAsync();
}
