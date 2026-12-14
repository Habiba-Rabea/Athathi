using System.Security.Claims;
using Athathi.Models.Entities.CustomManufacturing;
using Athathi.Models.Enums;
using Athathi.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Athathi.Areas.Customer.Controllers;

// Describe a custom piece, publish it to the vendors, and compare their quotes.
[Area("Customer")]
[Authorize(Roles = nameof(UserRole.Customer))]
public class CustomRequestsController : Controller
{
    private readonly ICustomRequestService _requests;
    private readonly IQuoteService _quotes;
    private readonly IFileStorageService _files;

    public CustomRequestsController(ICustomRequestService requests, IQuoteService quotes, IFileStorageService files)
    { _requests = requests; _quotes = quotes; _files = files; }

    private Guid CurrentUserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    public async Task<IActionResult> Index() =>
        View(await _requests.ListForCustomerAsync(CurrentUserId));

    [HttpGet]
    public IActionResult Create() => View(new CustomRequest());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CustomRequest model, List<IFormFile>? images)
    {
        var imageUrls = new List<string>();
        foreach (var image in images ?? new List<IFormFile>())
        {
            if (image.Length == 0) continue;
            var saved = await _files.SavePublicImageAsync(image, "custom-requests");
            if (!saved.Ok) { ModelState.AddModelError(string.Empty, saved.Error!); return View(model); }
            imageUrls.Add(saved.Url!);
        }

        try
        {
            await _requests.CreateAsync(CurrentUserId, model, imageUrls);
            TempData["Success"] = "The request was published to the vendors.";
            return RedirectToAction(nameof(Index));
        }
        catch (InvalidOperationException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return View(model);
        }
    }

    public async Task<IActionResult> Details(Guid id)
    {
        var request = await _requests.GetAsync(id);
        if (request is null || request.UserId != CurrentUserId) return NotFound();
        return View(request);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Accept(Guid id, Guid quoteId)
    {
        var (ok, error) = await _quotes.AcceptAsync(quoteId, CurrentUserId);
        TempData[ok ? "Success" : "Error"] = ok ? "The quote was accepted and the request is closed." : error;
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Close(Guid id)
    {
        var (ok, error) = await _requests.CloseAsync(id, CurrentUserId);
        TempData[ok ? "Success" : "Error"] = ok ? "The request was closed." : error;
        return RedirectToAction(nameof(Details), new { id });
    }
}
