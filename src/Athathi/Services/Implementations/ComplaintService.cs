using Athathi.Data;
using Athathi.Models.Entities.ReviewsReports;
using Athathi.Models.Enums;
using Athathi.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Athathi.Services.Implementations;

// Customer complaints to the admin.
public class ComplaintService : IComplaintService
{
    private readonly ApplicationDbContext _db;
    private readonly INotificationService _notifications;
    private readonly IAuditLogService _audit;

    public ComplaintService(ApplicationDbContext db, INotificationService notifications, IAuditLogService audit)
    { _db = db; _notifications = notifications; _audit = audit; }

    private IQueryable<Complaint> BaseQuery() =>
        _db.Complaints.Include(c => c.User).Include(c => c.Attachments);

    public async Task<Guid> SubmitAsync(Guid userId, string type, string subject, string description,
        IReadOnlyList<string>? attachmentUrls = null, IReadOnlyList<string>? attachmentTypes = null)
    {
        if (string.IsNullOrWhiteSpace(type)) type = "Other";
        if (string.IsNullOrWhiteSpace(subject))
            throw new InvalidOperationException("Please write a subject for the complaint.");
        if (string.IsNullOrWhiteSpace(description) || description.Trim().Length < 10)
            throw new InvalidOperationException("Please describe the problem in at least 10 characters.");

        var complaint = new Complaint
        {
            UserId = userId,
            Type = type.Trim(),
            Subject = subject.Trim(),
            Description = description.Trim(),
            Status = ComplaintStatus.Pending
        };

        var urls = attachmentUrls ?? Array.Empty<string>();
        var types = attachmentTypes ?? Array.Empty<string>();
        for (var i = 0; i < urls.Count; i++)
        {
            if (string.IsNullOrWhiteSpace(urls[i])) continue;
            complaint.Attachments.Add(new ComplaintAttachment
            {
                FileUrl = urls[i],
                FileType = i < types.Count ? types[i] : "file"
            });
        }

        _db.Complaints.Add(complaint);
        await _db.SaveChangesAsync();

        await _audit.LogAsync(userId, "ComplaintSubmitted", nameof(Complaint), complaint.Id, complaint.Type);
        return complaint.Id;
    }

    public Task<Complaint?> GetAsync(Guid id) =>
        BaseQuery().FirstOrDefaultAsync(c => c.Id == id);

    public async Task<IReadOnlyList<Complaint>> ListForUserAsync(Guid userId) =>
        await BaseQuery().Where(c => c.UserId == userId).OrderByDescending(c => c.CreatedAt).ToListAsync();

    public async Task<IReadOnlyList<Complaint>> ListForAdminAsync(ComplaintStatus? status)
    {
        var query = BaseQuery();
        if (status is not null) query = query.Where(c => c.Status == status);
        return await query.OrderBy(c => c.Status == ComplaintStatus.Pending ? 0 : 1)
                          .ThenByDescending(c => c.CreatedAt)
                          .ToListAsync();
    }

    public async Task StartAsync(Guid complaintId, Guid adminUserId)
    {
        var complaint = await _db.Complaints.FirstOrDefaultAsync(c => c.Id == complaintId)
            ?? throw new InvalidOperationException("The complaint was not found.");

        if (complaint.Status != ComplaintStatus.Pending)
            throw new InvalidOperationException("Only a pending complaint can be started.");

        complaint.Status = ComplaintStatus.InProgress;
        await _db.SaveChangesAsync();

        await _audit.LogAsync(adminUserId, "ComplaintInProgress", nameof(Complaint), complaint.Id);
    }

    public async Task ResolveAsync(Guid complaintId, Guid adminUserId, string notes)
    {
        if (string.IsNullOrWhiteSpace(notes))
            throw new InvalidOperationException("Please write how the complaint was resolved.");

        var complaint = await _db.Complaints.FirstOrDefaultAsync(c => c.Id == complaintId)
            ?? throw new InvalidOperationException("The complaint was not found.");

        if (complaint.Status == ComplaintStatus.Resolved)
            throw new InvalidOperationException("This complaint is already resolved.");

        complaint.Status = ComplaintStatus.Resolved;
        complaint.ResolutionNotes = notes.Trim();
        complaint.ResolvedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        await _notifications.NotifyAsync(
            complaint.UserId, NotificationType.ComplaintUpdate,
            "Your complaint was resolved",
            $"Complaint \"{complaint.Subject}\": {complaint.ResolutionNotes}",
            nameof(Complaint), complaint.Id);

        await _audit.LogAsync(adminUserId, "ComplaintResolved", nameof(Complaint), complaint.Id, complaint.ResolutionNotes);
    }
}
