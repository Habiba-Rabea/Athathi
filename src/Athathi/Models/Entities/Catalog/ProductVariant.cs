using Athathi.Models.Entities.Orders;
using System.ComponentModel.DataAnnotations;

namespace Athathi.Models.Entities.Catalog;

/// <summary>
/// A buyable option of a product (color + size) with its own price and stock.
/// </summary>
public class ProductVariant
{
    public Guid Id { get; set; }
    public string Sku { get; set; } = string.Empty;   // Unique stock-keeping code
    public string ColorName { get; set; } = string.Empty;
    public string ColorHex { get; set; } = string.Empty;   // For example #000000
    public decimal Width { get; set; }   // Dimensions (composite): width in cm
    public decimal Height { get; set; }   // Dimensions (composite): height in cm
    public decimal Price { get; set; }
    public int StockQuantity { get; set; }
    [Timestamp]
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();   // Concurrency token: stops two buyers taking the same last piece

    // Relationships
    public Guid ProductId { get; set; }
    public Product Product { get; set; } = null!;
    public ICollection<OrderItem> OrderItems { get; set; } = new List<OrderItem>();
    public ICollection<StockReservation> StockReservations { get; set; } = new List<StockReservation>();
}
