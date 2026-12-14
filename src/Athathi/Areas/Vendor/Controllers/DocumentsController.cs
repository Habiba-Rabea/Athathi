using System.Security.Claims;
using Athathi.Models.Enums;
using Athathi.Models.ViewModels.Vendor;
using Athathi.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;

namespace Athathi.Areas.Vendor.Controllers;

// Vendor > Documents: upload verification papers, see their status, download or delete them.
// This page has no verification filter on purpose: an unverified vendor must be able to reach it.
[Area("Vendor")]
[Authorize(Roles = nameof(UserRole.Vendor))]
public class DocumentsController : Controller
{
    private readonly IVendorService _vendors;
    private readonly IStringLocalizer<SharedResource> _t;
    public DocumentsController(IVendorService vendors, IStringLocalizer<SharedResource> t) { _vendors = vendors; _t = t; }

    private Guid CurrentUserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    public async Task<IActionResult> Index()
    {
        var vendor = await _vendors.GetByUserAsync(CurrentUserId);
        if (vendor is null) return NotFound();

        return View(new VendorDocumentsViewModel
        {
            StoreName = vendor.StoreName,
            Status = vendor.VerificationStatus,
            LastReviewNotes = vendor.VerificationReviews.OrderByDescending(r => r.ReviewedAt).Select(r => r.Notes).FirstOrDefault(),
            Documents = vendor.Documents.OrderByDescending(d => d.UploadedAt).Select(d => new VendorDocumentItemViewModel
            {
                Id = d.Id, DocumentType = d.DocumentType, FileName = d.FileName, Status = d.Status, UploadedAt = d.UploadedAt
            }).ToList()
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Upload(string documentType, IFormFile? file)
    {
        if (file is null || file.Length == 0)
        {
            TempData["Error"] = _t["Please choose a file."].Value;
            return RedirectToAction(nameof(Index));
        }

        var (ok, error) = await _vendors.AddDocumentAsync(CurrentUserId, documentType, file);
        if (ok) TempData["Success"] = _t["Document uploaded. It will be reviewed by the admin."].Value;
        else TempData["Error"] = error;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(Guid id)
    {
        var (ok, error) = await _vendors.DeleteDocumentAsync(CurrentUserId, id);
        if (ok) TempData["Success"] = _t["Document deleted."].Value;
        else TempData["Error"] = error;
        return RedirectToAction(nameof(Index));
    }

    // Private files are never served as normal static files: this action checks who is asking.
    [HttpGet]
    public async Task<IActionResult> Download(Guid id)
    {
        var file = await _vendors.OpenDocumentAsync(id, CurrentUserId, isAdmin: false);
        if (file is null) return NotFound();
        return File(file.Value.Content, Athathi.Helpers.FileValidator.ContentTypeOf(file.Value.FileName), file.Value.FileName);
    }
}
