using Athathi.Models.Entities.Orders;

namespace Athathi.Models.ViewModels.Admin;

// Numbers shown on the admin dashboard, plus the latest orders.
public class AdminDashboardViewModel
{
    public int Users { get; set; }
    public int Vendors { get; set; }
    public int PendingVendors { get; set; }
    public int Products { get; set; }
    public int PendingProducts { get; set; }
    public int Orders { get; set; }
    public decimal PaidRevenue { get; set; }
    public int OpenReturns { get; set; }
    public int OpenComplaints { get; set; }
    public int OpenReports { get; set; }
    public int PendingReviews { get; set; }
    public IReadOnlyList<Order> LatestOrders { get; set; } = Array.Empty<Order>();
}
