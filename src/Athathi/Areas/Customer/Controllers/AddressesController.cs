using System.Security.Claims;
using Athathi.Models.Entities.Identity;
using Athathi.Models.Enums;
using Athathi.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Athathi.Areas.Customer.Controllers;

// Add, edit, delete and choose the default delivery address.
[Area("Customer")]
[Authorize(Roles = nameof(UserRole.Customer))]
public class AddressesController : Controller
{
    private readonly IAddressService _addresses;

    public AddressesController(IAddressService addresses) => _addresses = addresses;

    private Guid CurrentUserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    public async Task<IActionResult> Index() =>
        View(await _addresses.ListAsync(CurrentUserId));

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Address address)
    {
        try
        {
            await _addresses.CreateAsync(CurrentUserId, address);
            TempData["Success"] = "The address was added.";
        }
        catch (InvalidOperationException ex)
        {
            TempData["Error"] = ex.Message;
        }
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Edit(Guid id)
    {
        var address = await _addresses.GetAsync(id, CurrentUserId);
        return address is null ? NotFound() : View(address);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(Address address)
    {
        var (ok, error) = await _addresses.UpdateAsync(CurrentUserId, address);
        if (!ok)
        {
            TempData["Error"] = error;
            return RedirectToAction(nameof(Edit), new { id = address.Id });
        }
        TempData["Success"] = "The address was updated.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(Guid id)
    {
        var removed = await _addresses.DeleteAsync(id, CurrentUserId);
        TempData[removed ? "Success" : "Error"] =
            removed ? "The address was removed." : "The address could not be removed.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SetDefault(Guid id)
    {
        await _addresses.SetDefaultAsync(id, CurrentUserId);
        TempData["Success"] = "The default address was changed.";
        return RedirectToAction(nameof(Index));
    }
}
