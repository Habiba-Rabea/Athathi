using Athathi.Models.Entities.Orders;
using Athathi.Models.Enums;

namespace Athathi.Services.Interfaces;

// Reading orders and moving them through their statuses.
public interface IOrderService
{
    Task<Order?> GetAsync(Guid id);
    Task<IReadOnlyList<Order>> ListForCustomerAsync(Guid customerId);
    Task<IReadOnlyList<Order>> ListForVendorAsync(Guid vendorProfileId);
    Task<IReadOnlyList<Order>> ListForAdminAsync();
    Task ChangeStatusAsync(Guid orderId, OrderStatus newStatus, string? notes = null);
    Task ConfirmDeliveryAsync(Guid orderId, Guid customerId);
    Task ShipAsync(Guid orderId, string shippingCompany, string? trackingNumber);
    Task<IReadOnlyList<VendorPayout>> ListPayoutsAsync(Guid vendorProfileId);
    Task<bool> BelongsToVendorAsync(Guid orderId, Guid vendorProfileId);
}
