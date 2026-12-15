using Athathi.Data;
using Athathi.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Athathi.Services.Implementations;

public class ShippingCalculationService : IShippingCalculationService
{
    private readonly ApplicationDbContext _dbContext;

    public ShippingCalculationService(ApplicationDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<VendorShippingQuote> CalculateForVendorAsync(
        Guid vendorProfileId,
        int governorateId,
        CancellationToken cancellationToken = default)
    {
        var rate = await _dbContext.VendorShippingRates
            .AsNoTracking()
            .Where(r => r.VendorProfileId == vendorProfileId && r.GovernorateId == governorateId)
            .Select(r => new
            {
                r.IsSupported,
                r.ShippingFee,
                r.EstimatedDays
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (rate is null || !rate.IsSupported)
        {
            return new VendorShippingQuote(
                VendorProfileId: vendorProfileId,
                GovernorateId: governorateId,
                IsSupported: false,
                ShippingFee: 0m,
                EstimatedDays: null,
                ErrorMessage: "التاجر لا يدعم الشحن إلى هذه المحافظة."
            );
        }

        var fee = rate.ShippingFee < 0m ? 0m : rate.ShippingFee;

        return new VendorShippingQuote(
            VendorProfileId: vendorProfileId,
            GovernorateId: governorateId,
            IsSupported: true,
            ShippingFee: fee,
            EstimatedDays: rate.EstimatedDays,
            ErrorMessage: null
        );
    }

    public async Task<IReadOnlyDictionary<Guid, VendorShippingQuote>> CalculateForVendorsAsync(
        IEnumerable<Guid> vendorProfileIds,
        int governorateId,
        CancellationToken cancellationToken = default)
    {
        var distinctIds = vendorProfileIds.Distinct().ToList();
        if (distinctIds.Count == 0)
            return new Dictionary<Guid, VendorShippingQuote>();

        var rates = await _dbContext.VendorShippingRates
            .AsNoTracking()
            .Where(r => distinctIds.Contains(r.VendorProfileId) && r.GovernorateId == governorateId)
            .ToDictionaryAsync(r => r.VendorProfileId, cancellationToken);

        var result = new Dictionary<Guid, VendorShippingQuote>(distinctIds.Count);

        foreach (var vendorId in distinctIds)
        {
            if (!rates.TryGetValue(vendorId, out var rate) || !rate.IsSupported)
            {
                result[vendorId] = new VendorShippingQuote(
                    VendorProfileId: vendorId,
                    GovernorateId: governorateId,
                    IsSupported: false,
                    ShippingFee: 0m,
                    EstimatedDays: null,
                    ErrorMessage: "التاجر لا يدعم الشحن إلى هذه المحافظة."
                );
                continue;
            }

            result[vendorId] = new VendorShippingQuote(
                VendorProfileId: vendorId,
                GovernorateId: governorateId,
                IsSupported: true,
                ShippingFee: rate.ShippingFee < 0m ? 0m : rate.ShippingFee,
                EstimatedDays: rate.EstimatedDays,
                ErrorMessage: null
            );
        }

        return result;
    }
}
