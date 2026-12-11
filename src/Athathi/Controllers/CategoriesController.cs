using Athathi.Models.ViewModels.Products;
using Athathi.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace Athathi.Controllers;

// The categories page. Choosing a category opens the catalog filtered by it.
public class CategoriesController : Controller
{
    private readonly ICategoryService _categories;
    public CategoriesController(ICategoryService categories) => _categories = categories;

    public async Task<IActionResult> Index(Guid? id)
    {
        if (id is not null) return RedirectToAction("Index", "Catalog", new { categoryId = id });

        var categories = await _categories.GetAllAsync(onlyActive: true);
        return View(new CategoryIndexViewModel
        {
            Categories = categories.Select(c => new CategoryOptionViewModel { Id = c.Id, Name = c.Name }).ToList()
        });
    }
}
