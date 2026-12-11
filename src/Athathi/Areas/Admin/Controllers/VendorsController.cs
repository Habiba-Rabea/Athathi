using System.Security.Claims;
using Athathi.Models.Enums;
using Athathi.Models.ViewModels.Vendor;
using Athathi.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;

namespace Athathi.Areas.Admin.Controllers;

// Admin > Vendors: review the vendors' documents and approve or reject their stores.
[Area("Admin")]
[Authorize(Roles = nameof(UserRole.Admin))]
public class VendorsController : Controller
{
    private readonly IVendorService _vendors;
    private readonly IStringLocalizer<SharedResource> _t;
    public VendorsController(IVendorService vendors, IStringLocalizer<SharedResource> t) { _vendors = vendors; _t = t; }

    private Guid CurrentUserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    // filter: Pending (default), Approved, Rejected or All
    public async Task<IActionResult> Index(string? filter)
    {
        VendorVerificationStatus? status = Enum.TryParse<VendorVerificationStatus>(filter ?? "Pending", true, out var parsed) ? parsed : null;
        var vendors = await _vendors.ListAsync(status);

        return View(new VendorListViewModel
        {
            Filter = status,
            Items = vendors.Select(v => new VendorListItemViewModel
            {
                Id = v.Id, StoreName = v.StoreName, OwnerName = v.User.FullName, OwnerEmail = v.User.Email ?? "",
                Status = v.VerificationStatus, CreatedAt = v.CreatedAt, DocumentCount = v.Documents.Count
            }).ToList()
        });
    }

    public async Task<IActionResult> Details(Guid id)
    {
        var v = await _vendors.GetWithDetailsAsync(id);
        if (v is null) return NotFound();

        return View(new VendorReviewDetailsViewModel
        {
            Id = v.Id, StoreName = v.StoreName, Description = v.Description, Phone = v.Phone, Address = v.Address,
            OwnerName = v.User.FullName, OwnerEmail = v.User.Email ?? "", CommissionRate = v.CommissionRate, Status = v.VerificationStatus,
            Documents = v.Documents.OrderByDescending(d => d.UploadedAt).Select(d => new VendorDocumentItemViewModel
            {
                Id = d.Id, DocumentType = d.DocumentType, FileName = d.FileName, Status = d.Status, UploadedAt = d.UploadedAt
            }).ToList(),
            Reviews = v.VerificationReviews.OrderByDescending(r => r.ReviewedAt).Select(r => new VendorReviewHistoryItemViewModel
            {
                Decision = r.Decision, Notes = r.Notes, ReviewedAt = r.ReviewedAt
            }).ToList()
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Review(Guid id, VendorVerificationStatus decision, string? notes)
    {
        var (ok, error) = await _vendors.ReviewAsync(id, CurrentUserId, decision, notes);
        if (ok) TempData["Success"] = _t[decision == VendorVerificationStatus.Approved ? "The store has been approved." : "The store has been rejected."].Value;
        else TempData["Error"] = error;
        return RedirectToAction(nameof(Details), new { id });
    }

    // The admin can open any vendor document (the files are private, never served as static files).
    [HttpGet]
    public async Task<IActionResult> Download(Guid documentId)
    {
        var file = await _vendors.OpenDocumentAsync(documentId, CurrentUserId, isAdmin: true);
        if (file is null) return NotFound();
        return File(file.Value.Content, Athathi.Helpers.FileValidator.ContentTypeOf(file.Value.FileName), file.Value.FileName);
    }
}
