using Athathi.Models.Entities.Returns;
using Athathi.Models.Enums;

namespace Athathi.Services.Interfaces;

// The return flow: the customer asks, the vendor answers, the customer escalates, the admin decides.
public interface IReturnService
{
    Task<ReturnRequest?> GetAsync(Guid id);
    Task<IReadOnlyList<ReturnRequest>> ListForCustomerAsync(Guid customerId);
    Task<IReadOnlyList<ReturnRequest>> ListForVendorAsync(Guid vendorProfileId);
    Task<IReadOnlyList<ReturnRequest>> ListForAdminAsync();

    // The customer asks to return some lines of a delivered order (inside the return window).
    Task<(bool Ok, string? Error)> RequestAsync(Guid customerId, Guid orderId, string reason, string description,
        IReadOnlyList<(Guid OrderItemId, int Quantity)> items, IReadOnlyList<string>? imageUrls = null);

    // The vendor accepts with a resolution, or rejects by passing no resolution.
    Task<(bool Ok, string? Error)> VendorRespondAsync(Guid returnRequestId, Guid vendorProfileId, string response, ReturnResolution? proposed);

    // The customer takes a rejected / unanswered request to the admin.
    Task<(bool Ok, string? Error)> EscalateAsync(Guid returnRequestId, Guid customerId);

    // The admin's final word; a Refund resolution also creates and processes the refund.
    Task<(bool Ok, string? Error)> AdminDecideAsync(Guid returnRequestId, Guid adminUserId, string decision, ReturnResolution? finalResolution);

    Task<(bool Ok, string? Error)> CloseAsync(Guid returnRequestId);
}
