using Athathi.Models.Enums;

namespace Athathi.Models.ViewModels.Vendor;

// The vendor's "Documents" page: where the store stands in verification and the files uploaded so far.
public class VendorDocumentsViewModel
{
    public string StoreName { get; set; } = string.Empty;
    public VendorVerificationStatus Status { get; set; }
    public string? LastReviewNotes { get; set; }   // the admin's reason, shown when the store was rejected
    public IReadOnlyList<VendorDocumentItemViewModel> Documents { get; set; } = Array.Empty<VendorDocumentItemViewModel>();
}

public class VendorDocumentItemViewModel
{
    public Guid Id { get; set; }
    public string DocumentType { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public DocumentStatus Status { get; set; }
    public DateTime UploadedAt { get; set; }
}

// The document types a vendor can choose from. (Stored as text for now: the plan has no enum for it.)
public static class VendorDocumentTypes
{
    public static readonly string[] All = { "NationalId", "CommercialRegister", "TaxCard", "Other" };

    // English label, also the translation key.
    public static string Label(string type) => type switch
    {
        "NationalId" => "National ID",
        "CommercialRegister" => "Commercial register",
        "TaxCard" => "Tax card",
        _ => "Other"
    };
}
