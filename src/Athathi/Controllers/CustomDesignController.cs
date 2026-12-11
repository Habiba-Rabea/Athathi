using System.Security.Claims;
using Athathi.Integrations.AI;
using Athathi.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Athathi.Controllers;

// Upload a photo of a piece and preview it in another color (AI, or a color overlay in the demo).
[Authorize]
public class CustomDesignController : Controller
{
    private readonly IDesignService _designs;
    private readonly IFileStorageService _files;
    private readonly DesignAIService _ai;

    public CustomDesignController(IDesignService designs, IFileStorageService files, DesignAIService ai)
    { _designs = designs; _files = files; _ai = ai; }

    private Guid CurrentUserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    public async Task<IActionResult> Index() =>
        View(await _designs.ListGenerationsAsync(CurrentUserId));

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Generate(IFormFile? image, string colorName, string colorHex)
    {
        if (image is null || image.Length == 0)
        {
            TempData["Error"] = "Choose a photo of the piece first.";
            return RedirectToAction(nameof(Index));
        }

        var saved = await _files.SavePublicImageAsync(image, "designs");
        if (!saved.Ok)
        {
            TempData["Error"] = saved.Error;
            return RedirectToAction(nameof(Index));
        }

        try
        {
            var id = await _designs.GenerateAsync(CurrentUserId, saved.Url!, colorName, colorHex);
            await _ai.RunAsync(id);
            return RedirectToAction(nameof(Result), new { id });
        }
        catch (InvalidOperationException ex)
        {
            TempData["Error"] = ex.Message;
            return RedirectToAction(nameof(Index));
        }
    }

    public async Task<IActionResult> Result(Guid id)
    {
        var generation = await _designs.GetGenerationAsync(id, CurrentUserId);
        return generation is null ? NotFound() : View(generation);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(Guid id, string name)
    {
        try
        {
            await _designs.SaveAsync(CurrentUserId, id, name);
            TempData["Success"] = "The design was saved.";
            return RedirectToAction("Index", "Designs", new { area = "Customer" });
        }
        catch (InvalidOperationException ex)
        {
            TempData["Error"] = ex.Message;
            return RedirectToAction(nameof(Result), new { id });
        }
    }
}
