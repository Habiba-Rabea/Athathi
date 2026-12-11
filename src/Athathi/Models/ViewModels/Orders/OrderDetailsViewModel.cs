using Athathi.Models.Enums;

namespace Athathi.Models.ViewModels.Orders;

// One order as shown to the customer, the vendor or the admin.
public class OrderDetailsViewModel
{
    public Guid Id { get; set; }
    public string OrderNumber { get; set; } = string.Empty;
    public OrderStatus Status { get; set; }
    public DateTime CreatedAt { get; set; }
    public string RecipientName { get; set; } = string.Empty;
    public string DeliveryAddress { get; set; } = string.Empty;
    public decimal Subtotal { get; set; }
    public decimal ShippingCost { get; set; }
    public decimal TotalAmount { get; set; }
    public string Currency { get; set; } = "EGP";
    public IReadOnlyList<OrderLineViewModel> Lines { get; set; } = Array.Empty<OrderLineViewModel>();
    public IReadOnlyList<OrderHistoryItemViewModel> History { get; set; } = Array.Empty<OrderHistoryItemViewModel>();
}

public class OrderLineViewModel
{
    public string ProductName { get; set; } = string.Empty;
    public string VariantText { get; set; } = string.Empty;
    public decimal UnitPrice { get; set; }
    public int Quantity { get; set; }
    public decimal LineTotal { get; set; }
}

public class OrderHistoryItemViewModel
{
    public OrderStatus Status { get; set; }
    public DateTime ChangedAt { get; set; }
    public string? Notes { get; set; }
}
