using Athathi.Models.Entities.AI;
using Athathi.Models.Entities.Catalog;
using Athathi.Models.Entities.Communication;
using Athathi.Models.Entities.CustomManufacturing;
using Athathi.Models.Entities.Identity;
using Athathi.Models.Entities.Orders;
using Athathi.Models.Entities.Returns;
using Athathi.Models.Entities.ReviewsReports;
using Athathi.Models.Entities.System;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Athathi.Models.Entities.Shipping;
namespace Athathi.Data;

// The single gateway to SQL Server. Inherits the Identity tables (users, roles...) and adds one DbSet per entity.
// ApplicationUser is not listed below because IdentityDbContext already exposes it as "Users".
public class ApplicationDbContext : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options) { }

    // AI
    public DbSet<DesignGeneration> DesignGenerations => Set<DesignGeneration>();
    public DbSet<SavedDesign> SavedDesigns => Set<SavedDesign>();

    // Catalog
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<ProductImage> ProductImages => Set<ProductImage>();
    public DbSet<ProductVariant> ProductVariants => Set<ProductVariant>();

    // Communication
    public DbSet<Conversation> Conversations => Set<Conversation>();
    public DbSet<Message> Messages => Set<Message>();
    public DbSet<MessageAttachment> MessageAttachments => Set<MessageAttachment>();

    // CustomManufacturing
    public DbSet<CustomRequest> CustomRequests => Set<CustomRequest>();
    public DbSet<CustomRequestImage> CustomRequestImages => Set<CustomRequestImage>();
    public DbSet<Quote> Quotes => Set<Quote>();

    // Identity
    public DbSet<Address> Addresses => Set<Address>();
    public DbSet<CustomerProfile> CustomerProfiles => Set<CustomerProfile>();
    public DbSet<VendorDocument> VendorDocuments => Set<VendorDocument>();
    public DbSet<VendorProfile> VendorProfiles => Set<VendorProfile>();
    public DbSet<VendorVerificationReview> VendorVerificationReviews => Set<VendorVerificationReview>();

    // Orders
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<OrderStatusHistory> OrderStatusHistories => Set<OrderStatusHistory>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<PaymentWebhookEvent> PaymentWebhookEvents => Set<PaymentWebhookEvent>();
    public DbSet<Refund> Refunds => Set<Refund>();
    public DbSet<Shipment> Shipments => Set<Shipment>();
    public DbSet<StockReservation> StockReservations => Set<StockReservation>();
    public DbSet<VendorPayout> VendorPayouts => Set<VendorPayout>();

    // Shipping
   public DbSet<Governorate> Governorates => Set<Governorate>();
   public DbSet<VendorShippingRate> VendorShippingRates => Set<VendorShippingRate>();
    // Returns
    public DbSet<ReturnImage> ReturnImages => Set<ReturnImage>();
    public DbSet<ReturnItem> ReturnItems => Set<ReturnItem>();
    public DbSet<ReturnRequest> ReturnRequests => Set<ReturnRequest>();
    public DbSet<ReturnStatusHistory> ReturnStatusHistories => Set<ReturnStatusHistory>();

    // ReviewsReports
    public DbSet<Complaint> Complaints => Set<Complaint>();
    public DbSet<ComplaintAttachment> ComplaintAttachments => Set<ComplaintAttachment>();
    public DbSet<Report> Reports => Set<Report>();
    public DbSet<Review> Reviews => Set<Review>();
    public DbSet<ReviewImage> ReviewImages => Set<ReviewImage>();

    // System
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<Notification> Notifications => Set<Notification>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder); // must come first: builds the Identity tables
        builder.ApplyConfigurationsFromAssembly(typeof(ApplicationDbContext).Assembly); // loads every *Configuration class
    }
}
