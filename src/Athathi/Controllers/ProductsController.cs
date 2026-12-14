using Athathi.Models.Enums;
using Athathi.Models.ViewModels.Products;
using Athathi.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace Athathi.Controllers;

// One product: pictures, variants, stock, reviews, and the "add to cart" buttons.
public class ProductsController : Controller
{
    private readonly IProductService _products;
    public ProductsController(IProductService products) => _products = products;

    public async Task<IActionResult> Details(Guid id)
    {
        var product = await _products.GetAsync(id);
        if (product is null || product.Status != ProductStatus.Published) return NotFound();

        return View(new ProductDetailsViewModel
        {
            Id = product.Id,
            Name = product.Name,
            Description = product.Description,
            CategoryId = product.Category.Id,
            CategoryName = product.Category.Name,
            VendorName = product.VendorProfile.StoreName,
            VendorProfileId = product.VendorProfileId,
            IsCustomizable = product.IsCustomizable,
            AverageRating = product.AverageRating,
            ReviewCount = product.ReviewCount,
            ImageUrls = product.Images.OrderByDescending(i => i.IsPrimary).ThenBy(i => i.DisplayOrder).Select(i => i.ImageUrl).ToList(),
            Variants = product.Variants.OrderBy(v => v.Price).Select(v => new VariantViewModel
            {
                Id = v.Id, Sku = v.Sku, ColorName = v.ColorName, ColorHex = v.ColorHex,
                Width = v.Width, Height = v.Height, Price = v.Price, InStock = v.StockQuantity > 0
            }).ToList(),
            // Only approved reviews are public (pending and rejected ones stay hidden).
            Reviews = product.Reviews
                .Where(r => r.Status == ReviewStatus.Approved)
                .OrderByDescending(r => r.CreatedAt)
                .Select(r => new ProductReviewViewModel
                {
                    UserName = r.User.FullName, Rating = r.Rating, Comment = r.Comment, CreatedAt = r.CreatedAt
                }).ToList()
        });
    }
}
