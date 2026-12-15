using Athathi.Data;
using Athathi.Models.Enums;
using Athathi.Models.ViewModels.Admin;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Athathi.Areas.Admin.Controllers;

// Overview numbers for the platform: users, orders, money and the queues that need a decision.
[Area("Admin")]
[Authorize(Roles = nameof(UserRole.Admin))]
public class DashboardController : Controller
{
    private readonly ApplicationDbContext _db;

    public DashboardController(ApplicationDbContext db) => _db = db;

    public async Task<IActionResult> Index()
    {
        var model = new AdminDashboardViewModel
        {
            Users = await _db.Users.CountAsync(),
            Vendors = await _db.VendorProfiles.CountAsync(),
            PendingVendors = await _db.VendorProfiles.CountAsync(v => v.VerificationStatus == VendorVerificationStatus.Pending),
            Products = await _db.Products.CountAsync(),
            PublishedProducts = await _db.Products.CountAsync(p => p.Status == ProductStatus.Published),
            PendingProducts = await _db.Products.CountAsync(p => p.Status == ProductStatus.PendingApproval),
            Orders = await _db.Orders.CountAsync(),
            PaidRevenue = await _db.Payments
                .Where(p => p.PaymentStatus == PaymentStatus.Successful || p.PaymentStatus == PaymentStatus.PartiallyRefunded)
                .SumAsync(p => (decimal?)p.Amount) ?? 0m,
            OpenReturns = await _db.ReturnRequests.CountAsync(r =>
                r.Status == ReturnStatus.Pending || r.Status == ReturnStatus.UnderReview),
            OpenComplaints = await _db.Complaints.CountAsync(c => c.Status != ComplaintStatus.Resolved),
            OpenReports = await _db.Reports.CountAsync(r => r.Status == ReportStatus.Pending || r.Status == ReportStatus.UnderReview),
            PendingReviews = await _db.Reviews.CountAsync(r => r.Status == ReviewStatus.Pending),
            PendingVendorQueue = await _db.VendorProfiles.AsNoTracking()
                .Include(v => v.User)
                .Where(v => v.VerificationStatus == VendorVerificationStatus.Pending)
                .OrderByDescending(v => v.CreatedAt)
                .Take(8)
                .Select(v => new PendingVendorQueueItem(
                    v.Id,
                    v.StoreName,
                    v.User != null ? (v.User.FullName ?? v.User.Email ?? "-") : "-",
                    v.VerificationStatus.ToString()
                ))
                .ToListAsync(),
            LatestOrders = await _db.Orders.AsNoTracking()
                .Include(o => o.Customer)
                .Include(o => o.Items)
                .OrderByDescending(o => o.CreatedAt)
                .Take(8)
                .ToListAsync()
        };

        return View(model);
    }
}
