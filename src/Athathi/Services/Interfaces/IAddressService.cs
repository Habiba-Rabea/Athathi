using Athathi.Models.Entities.Identity;

namespace Athathi.Services.Interfaces;

// The delivery addresses saved by a customer.
public interface IAddressService
{
    Task<IReadOnlyList<Address>> ListAsync(Guid userId);
    Task<Address?> GetAsync(Guid id, Guid userId);
    Task<Address?> GetDefaultAsync(Guid userId);
    Task<Guid> CreateAsync(Guid userId, Address address);
    Task<(bool Ok, string? Error)> UpdateAsync(Guid userId, Address address);
    Task<bool> DeleteAsync(Guid id, Guid userId);
    Task SetDefaultAsync(Guid id, Guid userId);
}
