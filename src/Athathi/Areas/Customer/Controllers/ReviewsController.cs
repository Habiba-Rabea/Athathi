using System.Security.Claims;
using Athathi.Models.Entities.ReviewsReports;
using Athathi.Models.Enums;
using Athathi.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Athathi.Areas.Customer.Controllers;

// Write reviews for received products and follow the admin's moderation result.
[Area("Customer")]
[Authorize(Roles = nameof(UserRole.Customer))]
public class ReviewsController : Controller
{
    private readonly IReviewService _reviews;
    private readonly IProductService _products;
    private readonly IFileStorageService _files;

    public ReviewsController(IReviewService reviews, IProductService products, IFileStorageService files)
    { _reviews = reviews; _products = products; _files = files; }

    private Guid CurrentUserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    public async Task<IActionResult> Index() =>
        View(await _reviews.ListForCustomerAsync(CurrentUserId));

    [HttpGet]
    public async Task<IActionResult> Create(Guid productId)
    {
        var product = await _products.GetAsync(productId);
        if (product is null) return NotFound();
        if (!await _reviews.CanReviewAsync(CurrentUserId, productId))
        {
            TempData["Error"] = "You can review the product only once and only after receiving it.";
            return RedirectToAction(nameof(Index));
        }

        ViewBag.Product = product;
        return View(new Review { ProductId = productId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Guid productId, byte rating, string? comment, List<IFormFile>? images)
    {
        var imageUrls = new List<string>();
        foreach (var image in images ?? new List<IFormFile>())
        {
            if (image.Length == 0) continue;
            var saved = await _files.SavePublicImageAsync(image, "reviews");
            if (!saved.Ok)
            {
                ModelState.AddModelError(string.Empty, saved.Error!);
                return await BackToFormAsync(productId, rating, comment);
            }
            imageUrls.Add(saved.Url!);
        }

        try
        {
            await _reviews.CreateAsync(CurrentUserId, productId, rating, comment, imageUrls);
            TempData["Success"] = "Thank you. Your review was sent to the admin for approval.";
            return RedirectToAction(nameof(Index));
        }
        catch (InvalidOperationException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return await BackToFormAsync(productId, rating, comment);
        }
    }

    private async Task<IActionResult> BackToFormAsync(Guid productId, byte rating, string? comment)
    {
        var product = await _products.GetAsync(productId);
        if (product is null) return NotFound();
        ViewBag.Product = product;
        return View(new Review { ProductId = productId, Rating = rating, Comment = comment });
    }
}
