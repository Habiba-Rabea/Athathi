using Athathi.Models.Entities.Identity;
using Athathi.Models.Enums;
using Athathi.Models.ViewModels.Vendor;

namespace Athathi.Services.Interfaces;

// Module A (Vendor Onboarding): a vendor registers, uploads documents, and an admin approves or rejects the store.
public interface IVendorService
{
    // Creates the account (Vendor role) and the store (status Pending), then signs the vendor in. Empty list = success.
    Task<IReadOnlyList<string>> RegisterVendorAsync(VendorRegistrationViewModel model);

    Task<VendorProfile?> GetByUserAsync(Guid userId);                 // with documents and review history
    Task<VendorProfile?> GetWithDetailsAsync(Guid vendorProfileId);   // same, plus the owner (for the admin)
    Task<IReadOnlyList<VendorProfile>> ListAsync(VendorVerificationStatus? status);

    Task<IReadOnlyList<string>> UpdateStoreAsync(Guid userId, VendorStoreViewModel model, IFormFile? logo);

    Task<(bool Ok, string? Error)> AddDocumentAsync(Guid userId, string documentType, IFormFile file);
    Task<(bool Ok, string? Error)> DeleteDocumentAsync(Guid userId, Guid documentId);

    // Opens a private document. A vendor can open only their own; an admin can open any. Null = not allowed / not found.
    Task<(Stream Content, string FileName)?> OpenDocumentAsync(Guid documentId, Guid requesterUserId, bool isAdmin);

    // The admin's decision. Updates the store, its pending documents, the review history, then notifies the vendor and writes the audit log.
    Task<(bool Ok, string? Error)> ReviewAsync(Guid vendorProfileId, Guid adminUserId, VendorVerificationStatus decision, string? notes);
}
