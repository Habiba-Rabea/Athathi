using Athathi.Data;
using Athathi.Models.Entities.Identity;
using Athathi.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Athathi.Services.Implementations;

// The customer's saved delivery addresses. Every user has at most one default.
public class AddressService : IAddressService
{
    private readonly ApplicationDbContext _db;
    public AddressService(ApplicationDbContext db) => _db = db;

    public async Task<IReadOnlyList<Address>> ListAsync(Guid userId) =>
        await _db.Addresses.AsNoTracking()
            .Where(a => a.UserId == userId)
            .OrderByDescending(a => a.IsDefault).ThenBy(a => a.City).ThenBy(a => a.Area)
            .ToListAsync();

    public Task<Address?> GetAsync(Guid id, Guid userId) =>
        _db.Addresses.AsNoTracking().FirstOrDefaultAsync(a => a.Id == id && a.UserId == userId);

    public Task<Address?> GetDefaultAsync(Guid userId) =>
        _db.Addresses.AsNoTracking().FirstOrDefaultAsync(a => a.UserId == userId && a.IsDefault);

    public async Task<Guid> CreateAsync(Guid userId, Address address)
    {
        Validate(address);

        var isFirst = !await _db.Addresses.AnyAsync(a => a.UserId == userId);
        address.UserId = userId;
        address.IsDefault = address.IsDefault || isFirst;   // the first address becomes the default
        if (address.IsDefault)
            await ClearDefaultAsync(userId);

        _db.Addresses.Add(address);
        await _db.SaveChangesAsync();
        return address.Id;
    }

    public async Task<(bool Ok, string? Error)> UpdateAsync(Guid userId, Address address)
    {
        var existing = await _db.Addresses.FirstOrDefaultAsync(a => a.Id == address.Id && a.UserId == userId);
        if (existing is null) return (false, "Address not found.");
        var error = Validate(address);
        if (error is not null) return (false, error);

        existing.Street = address.Street.Trim();
        existing.BuildingNumber = address.BuildingNumber.Trim();
        existing.ApartmentNumber = string.IsNullOrWhiteSpace(address.ApartmentNumber) ? null : address.ApartmentNumber.Trim();
        existing.Area = address.Area.Trim();
        existing.City = address.City.Trim();

        if (address.IsDefault && !existing.IsDefault)
        {
            await ClearDefaultAsync(userId);
            existing.IsDefault = true;
        }
        await _db.SaveChangesAsync();
        return (true, null);
    }

    public async Task<bool> DeleteAsync(Guid id, Guid userId)
    {
        var address = await _db.Addresses.FirstOrDefaultAsync(a => a.Id == id && a.UserId == userId);
        if (address is null) return false;

        var wasDefault = address.IsDefault;
        _db.Addresses.Remove(address);
        await _db.SaveChangesAsync();

        // If the default was removed, promote the next address.
        if (wasDefault)
        {
            var next = await _db.Addresses.Where(a => a.UserId == userId).OrderBy(a => a.City).FirstOrDefaultAsync();
            if (next is not null) { next.IsDefault = true; await _db.SaveChangesAsync(); }
        }
        return true;
    }

    public async Task SetDefaultAsync(Guid id, Guid userId)
    {
        var address = await _db.Addresses.FirstOrDefaultAsync(a => a.Id == id && a.UserId == userId);
        if (address is null) return;

        await ClearDefaultAsync(userId);
        address.IsDefault = true;
        await _db.SaveChangesAsync();
    }

    private async Task ClearDefaultAsync(Guid userId)
    {
        var defaults = await _db.Addresses.Where(a => a.UserId == userId && a.IsDefault).ToListAsync();
        foreach (var address in defaults) address.IsDefault = false;
    }

    private static string? Validate(Address address)
    {
        if (string.IsNullOrWhiteSpace(address.Street)) return "The street is required.";
        if (string.IsNullOrWhiteSpace(address.BuildingNumber)) return "The building number is required.";
        if (string.IsNullOrWhiteSpace(address.Area)) return "The area is required.";
        if (string.IsNullOrWhiteSpace(address.City)) return "The city is required.";
        return null;
    }
}
