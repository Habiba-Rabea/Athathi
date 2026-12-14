using System.Security.Claims;
using Athathi.Models.Enums;
using Athathi.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Athathi.Areas.Customer.Controllers;

// Edit name, phone number and profile picture.
[Area("Customer")]
[Authorize(Roles = nameof(UserRole.Customer))]
public class ProfileController : Controller
{
    private readonly IAccountService _accounts;
    private readonly IFileStorageService _files;

    public ProfileController(IAccountService accounts, IFileStorageService files)
    { _accounts = accounts; _files = files; }

    private Guid CurrentUserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    public async Task<IActionResult> Index()
    {
        var profile = await _accounts.GetCustomerProfileAsync(CurrentUserId);
        return profile is null ? NotFound() : View(profile);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(string fullName, string? phoneNumber, IFormFile? avatar)
    {
        string? avatarUrl = null;
        if (avatar is { Length: > 0 })
        {
            var saved = await _files.SavePublicImageAsync(avatar, "avatars");
            if (!saved.Ok)
            {
                ModelState.AddModelError(string.Empty, saved.Error!);
                return await BackWithValuesAsync(fullName, phoneNumber);
            }
            avatarUrl = saved.Url;
        }

        var (ok, error) = await _accounts.UpdateCustomerProfileAsync(CurrentUserId, fullName, phoneNumber, avatarUrl);
        if (!ok)
        {
            ModelState.AddModelError(string.Empty, error!);
            return await BackWithValuesAsync(fullName, phoneNumber);
        }

        TempData["Success"] = "Your profile was saved.";
        return RedirectToAction(nameof(Index));
    }

    // Shows the form again with the name and phone the customer already typed (the picture and email stay as saved).
    private async Task<IActionResult> BackWithValuesAsync(string fullName, string? phoneNumber)
    {
        var profile = await _accounts.GetCustomerProfileAsync(CurrentUserId);
        if (profile is null) return NotFound();
        profile.FullName = fullName;
        profile.PhoneNumber = phoneNumber;
        return View(profile);
    }
}
