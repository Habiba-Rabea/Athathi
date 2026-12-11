namespace Athathi.Models.ViewModels.Shared;

// The numbers shown on a dashboard. Each area fills only the fields it needs.
public class DashboardSummaryViewModel
{
    public int TotalOrders { get; set; }
    public int OpenOrders { get; set; }
    public decimal TotalRevenue { get; set; }
    public int PendingVendorReviews { get; set; }   // admin dashboard
    public int PendingProducts { get; set; }        // admin dashboard
    public int NewUsers { get; set; }               // admin dashboard
    public decimal PendingPayout { get; set; }      // vendor dashboard
}
