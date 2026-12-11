using Athathi.Models.Entities.CustomManufacturing;

namespace Athathi.Services.Interfaces;

// The customers' custom (made to order) requests, and the vendors' browse of the open ones.
public interface ICustomRequestService
{
    Task<CustomRequest?> GetAsync(Guid id);
    Task<IReadOnlyList<CustomRequest>> ListForCustomerAsync(Guid userId);
    Task<IReadOnlyList<CustomRequest>> ListOpenAsync();
    Task<Guid> CreateAsync(Guid userId, CustomRequest request, IReadOnlyList<string>? imageUrls = null);
    Task<(bool Ok, string? Error)> CloseAsync(Guid requestId, Guid userId);
}
