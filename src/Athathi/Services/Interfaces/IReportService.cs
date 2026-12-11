using Athathi.Models.Entities.ReviewsReports;
using Athathi.Models.Enums;

namespace Athathi.Services.Interfaces;

// A user reports content or behaviour that breaks the rules; the admin reviews the report.
public interface IReportService
{
    Task<Guid> SubmitAsync(Guid reporterId, string description, string? relatedEntityType = null,
        Guid? relatedEntityId = null);

    Task<Report?> GetAsync(Guid id);
    Task<IReadOnlyList<Report>> ListForReporterAsync(Guid reporterId);
    Task<IReadOnlyList<Report>> ListForAdminAsync(ReportStatus? status);

    // Admin decision: UnderReview / Resolved / Rejected.
    Task UpdateStatusAsync(Guid reportId, Guid adminUserId, ReportStatus status, string? notes);
}
