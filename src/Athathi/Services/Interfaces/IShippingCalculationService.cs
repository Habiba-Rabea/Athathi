namespace Athathi.Services.Interfaces;

public sealed record VendorShippingQuote(
    Guid VendorProfileId,
    int GovernorateId,
    bool IsSupported,
    decimal ShippingFee,
    int? EstimatedDays,
    string? ErrorMessage
);

public interface IShippingCalculationService
{
    Task<VendorShippingQuote> CalculateForVendorAsync(
        Guid vendorProfileId,
        int governorateId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<Guid, VendorShippingQuote>> CalculateForVendorsAsync(
        IEnumerable<Guid> vendorProfileIds,
        int governorateId,
        CancellationToken cancellationToken = default);
}
