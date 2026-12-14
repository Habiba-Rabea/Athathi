using System.Security.Claims;
using Athathi.Filters;
using Athathi.Models.Entities.Catalog;
using Athathi.Models.Enums;
using Athathi.Models.ViewModels.Products;
using Athathi.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;

namespace Athathi.Areas.Vendor.Controllers;

// Vendor > Variants: colors, sizes, prices and stock for one product.
[Area("Vendor")]
[Authorize(Roles = nameof(UserRole.Vendor))]
[ServiceFilter(typeof(VendorVerificationFilter))]
public class VariantsController : Controller
{
    private readonly IProductService _products;
    private readonly IVendorService _vendors;
    private readonly IStringLocalizer<SharedResource> _t;
    public VariantsController(IProductService products, IVendorService vendors, IStringLocalizer<SharedResource> t)
    { _products = products; _vendors = vendors; _t = t; }

    private Guid CurrentUserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    public async Task<IActionResult> Index(Guid productId)
    {
        var vendor = await _vendors.GetByUserAsync(CurrentUserId);
        if (vendor is null) return NotFound();
        var product = await _products.GetAsync(productId);
        if (product is null || product.VendorProfileId != vendor.Id) return NotFound();

        return View(new VariantListViewModel
        {
            ProductId = product.Id,
            ProductName = product.Name,
            ProductStatus = product.Status,
            Items = product.Variants.OrderBy(v => v.Price).Select(v => new VariantRowViewModel
            {
                Id = v.Id, Sku = v.Sku, ColorName = v.ColorName, ColorHex = v.ColorHex,
                Width = v.Width, Height = v.Height, Price = v.Price, StockQuantity = v.StockQuantity
            }).ToList()
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Add(Guid productId, string sku, string colorName, string colorHex,
        decimal width, decimal height, decimal price, int stock)
    {
        var vendor = await _vendors.GetByUserAsync(CurrentUserId);
        if (vendor is null) return NotFound();

        var (ok, error) = await _products.AddVariantAsync(vendor.Id, productId, new ProductVariant
        {
            Sku = sku ?? "", ColorName = colorName ?? "", ColorHex = colorHex ?? "",
            Width = width, Height = height, Price = price, StockQuantity = stock
        });
        TempData[ok ? "Success" : "Error"] = ok ? _t["Variant added."].Value : error;
        return RedirectToAction(nameof(Index), new { productId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Update(Guid productId, Guid variantId, string sku, string colorName, string colorHex,
        decimal width, decimal height, decimal price, int stock)
    {
        var vendor = await _vendors.GetByUserAsync(CurrentUserId);
        if (vendor is null) return NotFound();

        var (ok, error) = await _products.UpdateVariantAsync(vendor.Id, variantId, new ProductVariant
        {
            Sku = sku ?? "", ColorName = colorName ?? "", ColorHex = colorHex ?? "",
            Width = width, Height = height, Price = price, StockQuantity = stock
        });
        TempData[ok ? "Success" : "Error"] = ok ? _t["Variant updated."].Value : error;
        return RedirectToAction(nameof(Index), new { productId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(Guid productId, Guid variantId)
    {
        var vendor = await _vendors.GetByUserAsync(CurrentUserId);
        if (vendor is null) return NotFound();

        var (ok, error) = await _products.DeleteVariantAsync(vendor.Id, variantId);
        TempData[ok ? "Success" : "Error"] = ok ? _t["Variant deleted."].Value : error;
        return RedirectToAction(nameof(Index), new { productId });
    }
}
