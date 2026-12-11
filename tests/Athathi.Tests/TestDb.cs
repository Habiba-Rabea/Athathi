using Athathi.Data;
using Athathi.Models.Entities.Catalog;
using Athathi.Models.Entities.Identity;
using Athathi.Models.Entities.Orders;
using Athathi.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace Athathi.Tests;

// One fresh in-memory database per test, so tests never touch SQL Server.
public static class TestDb
{
    public static ApplicationDbContext Create()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase($"dsf-tests-{Guid.NewGuid():N}")
            .Options;
        return new ApplicationDbContext(options);
    }

    // A vendor, a published product with one variant, and a delivered order for the customer.
    public static (Product Product, ProductVariant Variant, Order Order) SeedPurchasedProduct(
        ApplicationDbContext db, Guid customerId)
    {
        var vendorUser = new ApplicationUser { Id = Guid.NewGuid(), FullName = "Vendor", UserName = "v@test.local", Email = "v@test.local" };
        var vendor = new VendorProfile { Id = Guid.NewGuid(), UserId = vendorUser.Id, StoreName = "Wood", User = vendorUser };
        var category = new Category { Id = Guid.NewGuid(), Name = "Bedroom" };
        var product = new Product { Id = Guid.NewGuid(), Name = "Oak Bed", CategoryId = category.Id, VendorProfileId = vendor.Id };
        var variant = new ProductVariant
        {
            Id = Guid.NewGuid(), ProductId = product.Id, Sku = "OAK-1", ColorName = "Natural",
            ColorHex = "#8b5e34", Price = 4500, StockQuantity = 5
        };
        var order = new Order
        {
            Id = Guid.NewGuid(), OrderNumber = "ATH-TEST-1", CustomerId = customerId,
            VendorProfileId = vendor.Id, OrderStatus = OrderStatus.Delivered, ShippingCost = 50
        };
        order.Items.Add(new OrderItem
        {
            Id = Guid.NewGuid(), OrderId = order.Id, ProductVariantId = variant.Id,
            ProductNameSnapshot = product.Name, UnitPrice = 4500, Quantity = 1
        });

        db.Users.Add(vendorUser);
        db.VendorProfiles.Add(vendor);
        db.Categories.Add(category);
        db.Products.Add(product);
        db.ProductVariants.Add(variant);
        db.Orders.Add(order);
        db.SaveChanges();
        return (product, variant, order);
    }
}
