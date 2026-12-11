using Athathi.Models.ViewModels.Products;
using Athathi.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace Athathi.Controllers;

// The catalog: all published products with search, filters and paging.
public class CatalogController : Controller
{
    private readonly IProductService _products;
    private readonly ICategoryService _categories;

    public CatalogController(IProductService products, ICategoryService categories)
    {
        _products = products;
        _categories = categories;
    }

    public async Task<IActionResult> Index(ProductFilterViewModel filter)
    {
        var page = await _products.SearchAsync(filter);
        var categories = await _categories.GetAllAsync(onlyActive: true);

        return View(new ProductListViewModel
        {
            Filter = filter,
            Categories = categories
                .Select(c => new CategoryOptionViewModel { Id = c.Id, Name = c.Name })
                .ToList(),
            Items = page.Items.Select(ToCard).ToList(),
            Pagination = page.Pagination
        });
    }

    internal static ProductCardViewModel ToCard(Models.Entities.Catalog.Product product) => new()
    {
        Id = product.Id,
        DefaultVariantId = product.Variants
            .OrderBy(v => v.Price)
            .Select(v => (Guid?)v.Id)
            .FirstOrDefault(),
        Name = product.Name,
        PrimaryImageUrl = product.Images
            .OrderByDescending(i => i.IsPrimary)
            .ThenBy(i => i.DisplayOrder)
            .Select(i => i.ImageUrl)
            .FirstOrDefault(),
        StartingPrice = product.Variants.Count == 0 ? 0 : product.Variants.Min(v => v.Price),
        AverageRating = product.AverageRating,
        ReviewCount = product.ReviewCount,
        VendorName = product.VendorProfile.StoreName
    };
}
