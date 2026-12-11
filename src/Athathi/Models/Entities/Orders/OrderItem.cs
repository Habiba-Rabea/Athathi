using Athathi.Models.Entities.Catalog;

namespace Athathi.Models.Entities.Orders;

/// <summary>
/// One line of an order. Name and price are copied at purchase time (snapshot).
/// </summary>
public class OrderItem
{
    public Guid Id { get; set; }
    public string ItemType { get; set; } = "Product";   // Temporary string: the plan has no enum for this yet.
    public string ProductNameSnapshot { get; set; } = string.Empty;
    public string VariantSnapshot { get; set; } = string.Empty;
    public decimal UnitPrice { get; set; }   // Price at the time of purchase
    public int Quantity { get; set; }
    public decimal LineTotal => UnitPrice * Quantity;   // Derived

    // Relationships
    public Guid OrderId { get; set; }
    public Order Order { get; set; } = null!;
    public Guid? ProductVariantId { get; set; }
    public ProductVariant? ProductVariant { get; set; }
}
