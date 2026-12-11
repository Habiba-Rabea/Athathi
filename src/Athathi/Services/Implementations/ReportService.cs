using Athathi.Data;
using Athathi.Models.Entities.ReviewsReports;
using Athathi.Models.Enums;
using Athathi.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Athathi.Services.Implementations;

// User reports about products, reviews or vendors, and the admin's decision.
public class ReportService : IReportService
{
    private static readonly string[] AllowedTypes = { "Product", "Review", "Vendor", "User" };

    private readonly ApplicationDbContext _db;
    private readonly INotificationService _notifications;
    private readonly IAuditLogService _audit;

    public ReportService(ApplicationDbContext db, INotificationService notifications, IAuditLogService audit)
    { _db = db; _notifications = notifications; _audit = audit; }

    public async Task<Guid> SubmitAsync(Guid reporterId, string description, string? relatedEntityType = null,
        Guid? relatedEntityId = null)
    {
        if (string.IsNullOrWhiteSpace(description) || description.Trim().Length < 10)
            throw new InvalidOperationException("Please describe the problem in at least 10 characters.");

        if (!string.IsNullOrWhiteSpace(relatedEntityType))
        {
            if (!AllowedTypes.Contains(relatedEntityType))
                throw new InvalidOperationException("Unknown report type.");
            if (relatedEntityId is null)
                throw new InvalidOperationException("The reported item is missing.");
        }

        var report = new Report
        {
            ReporterId = reporterId,
            Description = description.Trim(),
            RelatedEntityType = string.IsNullOrWhiteSpace(relatedEntityType) ? null : relatedEntityType,
            RelatedEntityId = relatedEntityId
        };

        _db.Reports.Add(report);
        await _db.SaveChangesAsync();

        await _audit.LogAsync(reporterId, "ReportSubmitted", nameof(Report), report.Id, report.RelatedEntityType);
        return report.Id;
    }

    public Task<Report?> GetAsync(Guid id) =>
        _db.Reports.AsNoTracking().Include(r => r.Reporter).FirstOrDefaultAsync(r => r.Id == id);

    public async Task<IReadOnlyList<Report>> ListForReporterAsync(Guid reporterId) =>
        await _db.Reports.AsNoTracking().Where(r => r.ReporterId == reporterId)
            .OrderByDescending(r => r.CreatedAt).ToListAsync();

    public async Task<IReadOnlyList<Report>> ListForAdminAsync(ReportStatus? status)
    {
        var query = _db.Reports.AsNoTracking().Include(r => r.Reporter).AsQueryable();
        if (status is not null) query = query.Where(r => r.Status == status);
        return await query.OrderBy(r => r.Status == ReportStatus.Pending ? 0 : 1)
                          .ThenByDescending(r => r.CreatedAt)
                          .ToListAsync();
    }

    public async Task UpdateStatusAsync(Guid reportId, Guid adminUserId, ReportStatus status, string? notes)
    {
        if (status == ReportStatus.Pending)
            throw new InvalidOperationException("The report must be moved to a decision.");

        var report = await _db.Reports.FirstOrDefaultAsync(r => r.Id == reportId)
            ?? throw new InvalidOperationException("The report was not found.");

        report.Status = status;
        report.ResolutionNotes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        report.ResolvedAt = status is ReportStatus.Resolved or ReportStatus.Rejected ? DateTime.UtcNow : null;
        await _db.SaveChangesAsync();

        await _notifications.NotifyAsync(
            report.ReporterId, NotificationType.ReportUpdate,
            "Your report was updated",
            $"Your report is now: {status}.",
            nameof(Report), report.Id);

        await _audit.LogAsync(adminUserId, $"Report{status}", nameof(Report), report.Id, report.ResolutionNotes);
    }
}
