using Athathi.Models.Entities.Identity;

namespace Athathi.Models.ViewModels.Orders;

// The checkout page: the form, the cart lines read from the cookie, and the saved addresses.
public class CheckoutPageViewModel
{
    public CheckoutViewModel Form { get; set; } = new();
    public IReadOnlyList<CartLineViewModel> Lines { get; set; } = Array.Empty<CartLineViewModel>();
    public IReadOnlyList<Address> Addresses { get; set; } = Array.Empty<Address>();
    public IReadOnlyList<GovernorateOptionViewModel> Governorates { get; set; } = Array.Empty<GovernorateOptionViewModel>();
    public IReadOnlyList<VendorShippingSummaryViewModel> VendorShipping { get; set; } = Array.Empty<VendorShippingSummaryViewModel>();
    public decimal ShippingCost { get; set; }

    public decimal Subtotal => Lines.Sum(l => l.LineTotal);
    public decimal Total => Subtotal + ShippingCost;
    public bool IsEmpty => Lines.Count == 0;
}

public class GovernorateOptionViewModel
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
}

public class VendorShippingSummaryViewModel
{
    public Guid VendorProfileId { get; set; }
    public string VendorName { get; set; } = string.Empty;
    public decimal ItemsSubtotal { get; set; }
    public decimal ShippingCost { get; set; }
    public int? EstimatedDays { get; set; }
    public bool IsAvailable { get; set; } = true;
}

// One cart line, re-read from the database (never from the cookie).
public class CartLineViewModel
{
    public Guid VariantId { get; set; }
    public Guid ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string VendorName { get; set; } = string.Empty;
    public string VariantText { get; set; } = string.Empty;
    public string ColorHex { get; set; } = string.Empty;
    public decimal UnitPrice { get; set; }
    public int Quantity { get; set; }
    public int StockQuantity { get; set; }
    public string? ImageUrl { get; set; }
    public decimal LineTotal => UnitPrice * Quantity;
}

/// <summary>State of a checkout as the customer sees it on the payment page.</summary>
public enum PayPageState { Unpaid, Paid, Cancelled, Refunded }

public class PayItemViewModel
{
    public string Name { get; set; } = string.Empty;
    public string? Variant { get; set; }
    public int Quantity { get; set; }
    public decimal LineTotal { get; set; }
}

public class PayOrderViewModel
{
    public Guid OrderId { get; set; }
    public string OrderNumber { get; set; } = string.Empty;
    public string VendorName { get; set; } = string.Empty;
    public Enums.OrderStatus OrderStatus { get; set; }
    public Enums.PaymentStatus? PaymentStatus { get; set; }
    public string? FailureReason { get; set; }
    public List<PayItemViewModel> Items { get; set; } = new();
    public decimal Subtotal { get; set; }
    public decimal ShippingCost { get; set; }
    public decimal Total => Subtotal + ShippingCost;
}

/// <summary>The payment page. One checkout can contain several orders (one per vendor) but is paid once.</summary>
public class PayPageViewModel
{
    public Guid AnchorOrderId { get; set; }
    public bool Placed { get; set; }
    /// <summary>The customer just came back from the Paymob card page; the confirmation may still be on its way.</summary>
    public bool Returned { get; set; }
    public string Currency { get; set; } = "EGP";
    public List<PayOrderViewModel> Orders { get; set; } = new();
    public decimal GrandTotal => Orders.Sum(o => o.Total);

    /// <summary>Card payment through Paymob is configured.</summary>
    public bool CardPaymentAvailable { get; set; }
    /// <summary>Development only: no Paymob keys, so a successful payment can be simulated.</summary>
    public bool AllowSimulation { get; set; }
    /// <summary>The stock hold ends at this time (UTC). The customer must pay before it.</summary>
    public DateTime? PayBeforeUtc { get; set; }

    public PayPageState State
    {
        get
        {
            var payments = Orders.Select(o => o.PaymentStatus).ToList();
            if (payments.Count > 0 && payments.All(p => p is Enums.PaymentStatus.Refunded)) return PayPageState.Refunded;
            if (payments.Count > 0 && payments.All(p => p is Enums.PaymentStatus.Successful or Enums.PaymentStatus.PartiallyRefunded or Enums.PaymentStatus.Refunded))
                return PayPageState.Paid;
            if (Orders.Any(o => o.OrderStatus == Enums.OrderStatus.Pending && o.PaymentStatus == Enums.PaymentStatus.Pending))
                return PayPageState.Unpaid;
            return PayPageState.Cancelled;
        }
    }

    public bool CanPay => State == PayPageState.Unpaid;
}
