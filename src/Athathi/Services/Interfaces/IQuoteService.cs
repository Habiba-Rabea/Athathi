using Athathi.Models.Entities.CustomManufacturing;

namespace Athathi.Services.Interfaces;

// Vendors' price offers for custom requests.
public interface IQuoteService
{
    Task<Quote?> GetAsync(Guid id);
    Task<Guid> SubmitAsync(Guid vendorProfileId, Guid customRequestId, Quote quote);
    Task<(bool Ok, string? Error)> AcceptAsync(Guid quoteId, Guid customerId);
    Task<IReadOnlyList<Quote>> ListForRequestAsync(Guid customRequestId);
    Task<IReadOnlyList<Quote>> ListForVendorAsync(Guid vendorProfileId);
}
