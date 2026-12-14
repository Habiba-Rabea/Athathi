using Athathi.Models.Enums;
using Athathi.Models.ViewModels.Products;
using Athathi.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;

namespace Athathi.Areas.Admin.Controllers;

// Admin > Products: approve, reject or hide products added by vendors.
[Area("Admin")]
[Authorize(Roles = nameof(UserRole.Admin))]
public class ProductsController : Controller
{
    private readonly IProductService _products;
    private readonly IStringLocalizer<SharedResource> _t;
    public ProductsController(IProductService products, IStringLocalizer<SharedResource> t) { _products = products; _t = t; }

    // filter: PendingApproval (default), Published, Rejected, Draft or All
    public async Task<IActionResult> Index(string? filter)
    {
        ProductStatus? status = Enum.TryParse<ProductStatus>(filter ?? nameof(ProductStatus.PendingApproval), true, out var parsed) ? parsed : null;
        var products = await _products.ListForAdminAsync(status);

        return View(new AdminProductListViewModel
        {
            Filter = status,
            Items = products.Select(p => new AdminProductListItemViewModel
            {
                Id = p.Id, Name = p.Name, VendorName = p.VendorProfile.StoreName, CategoryName = p.Category.Name,
                Status = p.Status, StartingPrice = p.Variants.Count == 0 ? 0 : p.Variants.Min(v => v.Price),
                VariantCount = p.Variants.Count, ModerationNote = p.ModerationNote, CreatedAt = p.CreatedAt
            }).ToList()
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SetStatus(Guid id, ProductStatus status, string? note)
    {
        if (status == ProductStatus.Rejected && string.IsNullOrWhiteSpace(note))
        {
            TempData["Error"] = _t["Please write the reason for rejecting the product."].Value;
            return RedirectToAction(nameof(Index));
        }

        await _products.SetStatusAsync(id, status, note);
        TempData["Success"] = status == ProductStatus.Published
            ? _t["The product is now published."].Value
            : _t["The product status was updated."].Value;
        return RedirectToAction(nameof(Index));
    }
}
