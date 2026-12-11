using Athathi.Models.Entities.Catalog;
using Athathi.Models.Enums;
using Athathi.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;

namespace Athathi.Areas.Admin.Controllers;

// Admin > Categories: create and edit the categories shown to customers.
// A category is hidden (IsActive = false), never deleted, so its products keep working.
[Area("Admin")]
[Authorize(Roles = nameof(UserRole.Admin))]
public class CategoriesController : Controller
{
    private readonly ICategoryService _categories;
    private readonly IStringLocalizer<SharedResource> _t;
    public CategoriesController(ICategoryService categories, IStringLocalizer<SharedResource> t) { _categories = categories; _t = t; }

    public async Task<IActionResult> Index()
    {
        var categories = await _categories.GetAllAsync(onlyActive: false);
        return View(categories);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(string name, string? description)
    {
        name = (name ?? "").Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            TempData["Error"] = _t["The category name is required."].Value;
            return RedirectToAction(nameof(Index));
        }

        await _categories.CreateAsync(new Category { Name = name, Description = description?.Trim() });
        TempData["Success"] = _t["Category created."].Value;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(Guid id, string name, string? description)
    {
        var category = await _categories.GetAsync(id);
        if (category is null) return NotFound();

        name = (name ?? "").Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            TempData["Error"] = _t["The category name is required."].Value;
            return RedirectToAction(nameof(Index));
        }

        category.Name = name;
        category.Description = description?.Trim();
        await _categories.UpdateAsync(category);
        TempData["Success"] = _t["Category updated."].Value;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Toggle(Guid id)
    {
        var category = await _categories.GetAsync(id);
        if (category is null) return NotFound();

        await _categories.SetActiveAsync(id, !category.IsActive);
        TempData["Success"] = _t["Category updated."].Value;
        return RedirectToAction(nameof(Index));
    }
}
