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

// Vendor > My products: add products, send them for approval, and manage their variants.
// The verification filter keeps a store that is not approved yet away from these pages.
[Area("Vendor")]
[Authorize(Roles = nameof(UserRole.Vendor))]
[ServiceFilter(typeof(VendorVerificationFilter))]
public class ProductsController : Controller
{
    private readonly IProductService _products;
    private readonly IVendorService _vendors;
    private readonly ICategoryService _categories;
    private readonly IFileStorageService _files;
    private readonly IStringLocalizer<SharedResource> _t;

    public ProductsController(IProductService products, IVendorService vendors, ICategoryService categories,
        IFileStorageService files, IStringLocalizer<SharedResource> t)
    {
        _products = products; _vendors = vendors; _categories = categories; _files = files; _t = t;
    }

    private Guid CurrentUserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    public async Task<IActionResult> Index()
    {
        var vendor = await _vendors.GetByUserAsync(CurrentUserId);
        if (vendor is null) return NotFound();

        var products = await _products.ListForVendorAsync(vendor.Id);
        return View(new VendorProductListViewModel
        {
            Items = products.Select(p => new VendorProductListItemViewModel
            {
                Id = p.Id, Name = p.Name, CategoryName = p.Category.Name, Status = p.Status,
                StartingPrice = p.Variants.Count == 0 ? 0 : p.Variants.Min(v => v.Price),
                TotalStock = p.Variants.Sum(v => v.StockQuantity),
                VariantCount = p.Variants.Count,
                ImageUrl = p.Images.OrderByDescending(i => i.IsPrimary).Select(i => i.ImageUrl).FirstOrDefault(),
                ModerationNote = p.ModerationNote, UpdatedAt = p.UpdatedAt
            }).ToList()
        });
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        return View(await NewFormAsync());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ProductFormViewModel model, bool submitForApproval)
    {
        ValidateFirstVariant(model);
        var vendor = await _vendors.GetByUserAsync(CurrentUserId);
        if (vendor is null) return NotFound();
        if (!ModelState.IsValid) return View(await NewFormAsync(model));

        var product = new Product
        {
            Name = model.Name.Trim(),
            Description = model.Description.Trim(),
            CategoryId = model.CategoryId,
            IsCustomizable = model.IsCustomizable
        };

        var imageError = await AttachImageAsync(product, model.Image);
        if (imageError is not null)
        {
            ModelState.AddModelError(nameof(model.Image), imageError);
            return View(await NewFormAsync(model));
        }

        product.Variants.Add(new ProductVariant
        {
            Sku = model.VariantSku!.Trim(),
            ColorName = model.VariantColorName!.Trim(),
            ColorHex = model.VariantColorHex!.Trim(),
            Width = model.VariantWidth ?? 0,
            Height = model.VariantHeight ?? 0,
            Price = model.VariantPrice ?? 0,
            StockQuantity = model.VariantStock ?? 0
        });

        try
        {
            var id = await _products.CreateAsync(vendor.Id, product);
            if (submitForApproval) await _products.SetStatusAsync(id, ProductStatus.PendingApproval);
            TempData["Success"] = submitForApproval
                ? _t["The product was sent for approval."].Value
                : _t["The product was saved as a draft."].Value;
            return RedirectToAction(nameof(Index));
        }
        catch (InvalidOperationException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return View(await NewFormAsync(model));
        }
    }

    [HttpGet]
    public async Task<IActionResult> Edit(Guid id)
    {
        var vendor = await _vendors.GetByUserAsync(CurrentUserId);
        if (vendor is null) return NotFound();
        var product = await _products.GetAsync(id);
        if (product is null || product.VendorProfileId != vendor.Id) return NotFound();

        var form = await NewFormAsync();
        form.Id = product.Id;
        form.Name = product.Name;
        form.Description = product.Description;
        form.CategoryId = product.CategoryId;
        form.IsCustomizable = product.IsCustomizable;
        return View(form);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(ProductFormViewModel model, bool submitForApproval)
    {
        if (model.Id is not { } id) return BadRequest();
        var vendor = await _vendors.GetByUserAsync(CurrentUserId);
        if (vendor is null) return NotFound();
        if (!await _products.IsOwnedByVendorAsync(id, vendor.Id)) return NotFound();
        if (!ModelState.IsValid) return View(await NewFormAsync(model));

        try
        {
            await _products.UpdateAsync(new Product
            {
                Id = id, Name = model.Name.Trim(), Description = model.Description.Trim(),
                CategoryId = model.CategoryId, IsCustomizable = model.IsCustomizable
            });

            if (model.Image is not null)
            {
                var saved = await _files.SavePublicImageAsync(model.Image, "products");
                if (!saved.Ok) { ModelState.AddModelError(nameof(model.Image), saved.Error!); return View(await NewFormAsync(model)); }
                await _products.AddImageAsync(vendor.Id, id, saved.Url!, isPrimary: false);
            }

            if (submitForApproval) await _products.SetStatusAsync(id, ProductStatus.PendingApproval);
            TempData["Success"] = _t["Product updated."].Value;
            return RedirectToAction(nameof(Index));
        }
        catch (InvalidOperationException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return View(await NewFormAsync(model));
        }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Submit(Guid id)
    {
        var vendor = await _vendors.GetByUserAsync(CurrentUserId);
        if (vendor is null) return NotFound();
        if (!await _products.IsOwnedByVendorAsync(id, vendor.Id)) return NotFound();

        await _products.SetStatusAsync(id, ProductStatus.PendingApproval);
        TempData["Success"] = _t["The product was sent for approval."].Value;
        return RedirectToAction(nameof(Index));
    }

    private async Task<ProductFormViewModel> NewFormAsync(ProductFormViewModel? model = null)
    {
        var categories = await _categories.GetAllAsync(onlyActive: true);
        model ??= new ProductFormViewModel();
        model.Categories = categories.Select(c => new CategoryOptionViewModel { Id = c.Id, Name = c.Name }).ToList();
        return model;
    }

    private async Task<string?> AttachImageAsync(Product product, IFormFile? image)
    {
        if (image is null || image.Length == 0) return null;
        var saved = await _files.SavePublicImageAsync(image, "products");
        if (!saved.Ok) return saved.Error;
        product.Images.Add(new ProductImage { ImageUrl = saved.Url!, IsPrimary = true });
        return null;
    }

    private void ValidateFirstVariant(ProductFormViewModel model)
    {
        if (string.IsNullOrWhiteSpace(model.VariantSku)) ModelState.AddModelError(nameof(model.VariantSku), _t["The SKU is required."].Value);
        if (string.IsNullOrWhiteSpace(model.VariantColorName)) ModelState.AddModelError(nameof(model.VariantColorName), _t["The color name is required."].Value);
        if (string.IsNullOrWhiteSpace(model.VariantColorHex) || model.VariantColorHex.Trim().Length != 7 || !model.VariantColorHex.Trim().StartsWith('#'))
            ModelState.AddModelError(nameof(model.VariantColorHex), _t["The color has to be written as a hex value, for example #8b5e34."].Value);
        if (model.VariantPrice is null or < 0) ModelState.AddModelError(nameof(model.VariantPrice), _t["Enter a valid price."].Value);
        if (model.VariantStock is null or < 0) ModelState.AddModelError(nameof(model.VariantStock), _t["Enter a valid stock quantity."].Value);
    }
}
