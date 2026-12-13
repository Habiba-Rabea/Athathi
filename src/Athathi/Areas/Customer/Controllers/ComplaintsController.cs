using System.Security.Claims;
using Athathi.Models.Enums;
using Athathi.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Athathi.Areas.Customer.Controllers;

// Send a complaint to the admin and follow its status.
[Area("Customer")]
[Authorize(Roles = nameof(UserRole.Customer))]
public class ComplaintsController : Controller
{
    private readonly IComplaintService _complaints;
    private readonly IFileStorageService _files;

    public ComplaintsController(IComplaintService complaints, IFileStorageService files)
    { _complaints = complaints; _files = files; }

    private Guid CurrentUserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    public async Task<IActionResult> Index() =>
        View(await _complaints.ListForUserAsync(CurrentUserId));

    [HttpGet]
    public IActionResult Create() => View();

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(string type, string subject, string description, List<IFormFile>? attachments)
    {
        var urls = new List<string>();
        var types = new List<string>();
        foreach (var file in attachments ?? new List<IFormFile>())
        {
            if (file.Length == 0) continue;
            var saved = await _files.SavePublicImageAsync(file, "complaints");
            if (!saved.Ok) { ModelState.AddModelError(string.Empty, saved.Error!); return BackToForm(type, subject, description); }
            urls.Add(saved.Url!);
            types.Add(file.ContentType.StartsWith("image/") ? "image" : "file");
        }

        try
        {
            await _complaints.SubmitAsync(CurrentUserId, type, subject, description, urls, types);
            TempData["Success"] = "Your complaint was sent to the admin.";
            return RedirectToAction(nameof(Index));
        }
        catch (InvalidOperationException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return BackToForm(type, subject, description);
        }
    }

    // Shows the form again with the values the customer already typed.
    private IActionResult BackToForm(string type, string subject, string description)
    {
        ViewData["Type"] = type;
        ViewData["Subject"] = subject;
        ViewData["Description"] = description;
        return View();
    }

    public async Task<IActionResult> Details(Guid id)
    {
        var complaint = await _complaints.GetAsync(id);
        if (complaint is null || complaint.UserId != CurrentUserId) return NotFound();
        return View(complaint);
    }
}
