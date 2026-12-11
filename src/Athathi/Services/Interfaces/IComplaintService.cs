using Athathi.Models.Entities.ReviewsReports;
using Athathi.Models.Enums;

namespace Athathi.Services.Interfaces;

// Customer complaints to the admin.
public interface IComplaintService
{
    Task<Guid> SubmitAsync(Guid userId, string type, string subject, string description,
        IReadOnlyList<string>? attachmentUrls = null, IReadOnlyList<string>? attachmentTypes = null);

    Task<Complaint?> GetAsync(Guid id);
    Task<IReadOnlyList<Complaint>> ListForUserAsync(Guid userId);
    Task<IReadOnlyList<Complaint>> ListForAdminAsync(ComplaintStatus? status);

    // Admin marks the complaint as being looked into.
    Task StartAsync(Guid complaintId, Guid adminUserId);

    // Admin closes the complaint with the resolution notes (shown to the customer).
    Task ResolveAsync(Guid complaintId, Guid adminUserId, string notes);
}
