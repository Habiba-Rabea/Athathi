using System.Text.Json;
using Athathi.Data;
using Athathi.Models.Entities.Identity;
using Athathi.Models.Enums;
using Athathi.Models.ViewModels.Vendor;
using Athathi.Services.Interfaces;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace Athathi.Services.Implementations;

public class VendorService : IVendorService
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _users;
    private readonly SignInManager<ApplicationUser> _signIn;
    private readonly IFileStorageService _files;
    private readonly INotificationService _notifications;
    private readonly IAuditLogService _audit;
    private readonly IConfiguration _config;
    private readonly IStringLocalizer<SharedResource> _t;

    public VendorService(ApplicationDbContext db, UserManager<ApplicationUser> users, SignInManager<ApplicationUser> signIn,
        IFileStorageService files, INotificationService notifications, IAuditLogService audit, IConfiguration config, IStringLocalizer<SharedResource> t)
    {
        _db = db; _users = users; _signIn = signIn; _files = files; _notifications = notifications; _audit = audit; _config = config; _t = t;
    }

    public async Task<IReadOnlyList<string>> RegisterVendorAsync(VendorRegistrationViewModel model)
    {
        var storeName = model.StoreName.Trim();
        if (await _db.VendorProfiles.AnyAsync(v => v.StoreName == storeName))
            return new[] { _t["This store name is already taken."].Value };

        // The account and the store are saved together: if one fails, neither is kept.
        await using var tx = await _db.Database.BeginTransactionAsync();

        var user = new ApplicationUser { UserName = model.Email, Email = model.Email, FullName = model.FullName };
        var created = await _users.CreateAsync(user, model.Password);
        if (!created.Succeeded) return created.Errors.Select(e => e.Description).ToList();

        await _users.AddToRoleAsync(user, nameof(UserRole.Vendor));
        _db.VendorProfiles.Add(new VendorProfile
        {
            UserId = user.Id,
            StoreName = storeName,
            Description = model.StoreDescription,
            Phone = model.StorePhone,
            Address = model.StoreAddress,
            VerificationStatus = VendorVerificationStatus.Pending,
            // Open decision in the plan: fixed or per-category commission. For now one default from the settings.
            CommissionRate = _config.GetValue("Platform:DefaultCommissionRate", 10m)
        });
        await _db.SaveChangesAsync();
        await tx.CommitAsync();

        await _signIn.SignInAsync(user, isPersistent: false);
        return Array.Empty<string>();
    }

    public Task<VendorProfile?> GetByUserAsync(Guid userId) =>
        _db.VendorProfiles.AsNoTracking()
            .Include(v => v.Documents).Include(v => v.VerificationReviews)
            .FirstOrDefaultAsync(v => v.UserId == userId);

    public Task<VendorProfile?> GetWithDetailsAsync(Guid vendorProfileId) =>
        _db.VendorProfiles.AsNoTracking()
            .Include(v => v.User).Include(v => v.Documents).Include(v => v.VerificationReviews)
            .FirstOrDefaultAsync(v => v.Id == vendorProfileId);

    public async Task<IReadOnlyList<VendorProfile>> ListAsync(VendorVerificationStatus? status) =>
        await _db.VendorProfiles.AsNoTracking()
            .Include(v => v.User).Include(v => v.Documents)
            .Where(v => status == null || v.VerificationStatus == status)
            .OrderByDescending(v => v.CreatedAt)
            .ToListAsync();

    public async Task<IReadOnlyList<string>> UpdateStoreAsync(Guid userId, VendorStoreViewModel model, IFormFile? logo)
    {
        var vendor = await _db.VendorProfiles.FirstOrDefaultAsync(v => v.UserId == userId);
        if (vendor is null) return new[] { _t["Store not found."].Value };

        var storeName = model.StoreName.Trim();
        if (await _db.VendorProfiles.AnyAsync(v => v.StoreName == storeName && v.Id != vendor.Id))
            return new[] { _t["This store name is already taken."].Value };

        if (logo is not null && logo.Length > 0)
        {
            var saved = await _files.SavePublicImageAsync(logo, "vendors");
            if (!saved.Ok) return new[] { saved.Error! };
            vendor.LogoUrl = saved.Url;
        }

        vendor.StoreName = storeName;
        vendor.Description = model.Description;
        vendor.Phone = model.Phone;
        vendor.Address = model.Address;
        await _db.SaveChangesAsync();
        return Array.Empty<string>();
    }

    public async Task<(bool Ok, string? Error)> AddDocumentAsync(Guid userId, string documentType, IFormFile file)
    {
        if (!VendorDocumentTypes.All.Contains(documentType))
            return (false, _t["Please choose a document type."].Value);

        var vendor = await _db.VendorProfiles.FirstOrDefaultAsync(v => v.UserId == userId);
        if (vendor is null) return (false, _t["Store not found."].Value);

        // Documents are private: they are saved outside wwwroot and only opened through a permission check.
        var saved = await _files.SavePrivateAsync(file, "vendor-documents");
        if (!saved.Ok) return (false, saved.Error);

        var originalName = Path.GetFileName(file.FileName);
        _db.VendorDocuments.Add(new VendorDocument
        {
            VendorProfileId = vendor.Id,
            DocumentType = documentType,
            FileUrl = saved.RelativePath!,   // for private files this holds the relative path, not a web address
            FileName = originalName.Length > 200 ? originalName[..200] : originalName
        });

        // A rejected store that sends new documents goes back to the review queue.
        if (vendor.VerificationStatus == VendorVerificationStatus.Rejected)
            vendor.VerificationStatus = VendorVerificationStatus.Pending;

        await _db.SaveChangesAsync();
        return (true, null);
    }

    public async Task<(bool Ok, string? Error)> DeleteDocumentAsync(Guid userId, Guid documentId)
    {
        var document = await _db.VendorDocuments.Include(d => d.VendorProfile)
            .FirstOrDefaultAsync(d => d.Id == documentId && d.VendorProfile.UserId == userId);
        if (document is null) return (false, _t["Document not found."].Value);
        if (document.Status != DocumentStatus.Pending) return (false, _t["Only documents that are still pending can be deleted."].Value);

        _files.DeletePrivate(document.FileUrl);
        _db.VendorDocuments.Remove(document);
        await _db.SaveChangesAsync();
        return (true, null);
    }

    public async Task<(Stream Content, string FileName)?> OpenDocumentAsync(Guid documentId, Guid requesterUserId, bool isAdmin)
    {
        var document = await _db.VendorDocuments.AsNoTracking().Include(d => d.VendorProfile)
            .FirstOrDefaultAsync(d => d.Id == documentId);
        if (document is null) return null;

        // A vendor may only open their own documents.
        if (!isAdmin && document.VendorProfile.UserId != requesterUserId) return null;

        var stream = _files.OpenPrivate(document.FileUrl);
        return stream is null ? null : (stream, document.FileName);
    }

    public async Task<(bool Ok, string? Error)> ReviewAsync(Guid vendorProfileId, Guid adminUserId, VendorVerificationStatus decision, string? notes)
    {
        if (decision == VendorVerificationStatus.Pending)
            return (false, _t["Choose Approved or Rejected."].Value);
        if (decision == VendorVerificationStatus.Rejected && string.IsNullOrWhiteSpace(notes))
            return (false, _t["Please write the reason for rejecting the store."].Value);

        var vendor = await _db.VendorProfiles.Include(v => v.Documents).FirstOrDefaultAsync(v => v.Id == vendorProfileId);
        if (vendor is null) return (false, _t["Store not found."].Value);
        if (decision == VendorVerificationStatus.Approved && vendor.Documents.Count == 0)
            return (false, _t["The vendor has not uploaded any documents yet."].Value);

        // The documents that were waiting get the same answer as the store.
        var documentStatus = decision == VendorVerificationStatus.Approved ? DocumentStatus.Approved : DocumentStatus.Rejected;
        foreach (var document in vendor.Documents.Where(d => d.Status == DocumentStatus.Pending))
            document.Status = documentStatus;

        vendor.VerificationStatus = decision;
        _db.VendorVerificationReviews.Add(new VendorVerificationReview
        {
            VendorProfileId = vendor.Id, Decision = decision, Notes = notes?.Trim()
        });
        await _db.SaveChangesAsync();

        // Tell the vendor, and keep a record of who decided what.
        var approved = decision == VendorVerificationStatus.Approved;
        await _notifications.NotifyAsync(vendor.UserId, NotificationType.VendorVerification,
            approved ? "Your store was approved" : "Your store was rejected",
            approved ? "You can now add products and receive orders." : $"Reason: {notes!.Trim()}",
            nameof(VendorProfile), vendor.Id);
        await _audit.LogAsync(adminUserId, decision.ToString(), nameof(VendorProfile), vendor.Id,
            JsonSerializer.Serialize(new { decision = decision.ToString(), notes }));

        return (true, null);
    }
}
