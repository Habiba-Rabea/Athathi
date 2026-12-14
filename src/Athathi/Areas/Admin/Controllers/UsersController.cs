using System.Security.Claims;
using Athathi.Models.Enums;
using Athathi.Models.ViewModels.Account;
using Athathi.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Athathi.Areas.Admin.Controllers;

// List, search and deactivate user accounts.
[Area("Admin")]
[Authorize(Roles = nameof(UserRole.Admin))]
public class UsersController : Controller
{
    private readonly IAccountService _accounts;

    public UsersController(IAccountService accounts) => _accounts = accounts;

    private Guid CurrentUserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    public async Task<IActionResult> Index(string? search) =>
        View(new AdminUserListViewModel
        {
            Search = search,
            Items = await _accounts.ListUsersAsync(search)
        });

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Toggle(Guid id, bool active, string? search)
    {
        var (ok, error) = await _accounts.SetUserActiveAsync(CurrentUserId, id, active);
        TempData[ok ? "Success" : "Error"] = ok
            ? (active ? "The account was activated." : "The account was deactivated.")
            : error;
        return RedirectToAction(nameof(Index), new { search });
    }
}
