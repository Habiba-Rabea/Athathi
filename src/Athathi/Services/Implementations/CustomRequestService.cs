using Athathi.Data;
using Athathi.Models.Entities.CustomManufacturing;
using Athathi.Models.Enums;
using Athathi.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Athathi.Services.Implementations;

// The customers' custom requests. Vendors see every open request; the owner sees their own with the quotes.
public class CustomRequestService : ICustomRequestService
{
    private readonly ApplicationDbContext _db;
    public CustomRequestService(ApplicationDbContext db) => _db = db;

    public Task<CustomRequest?> GetAsync(Guid id) =>
        _db.CustomRequests.AsNoTracking()
            .Include(r => r.User)
            .Include(r => r.Images)
            .Include(r => r.Quotes).ThenInclude(q => q.VendorProfile)
            .FirstOrDefaultAsync(r => r.Id == id);

    public async Task<IReadOnlyList<CustomRequest>> ListForCustomerAsync(Guid userId) =>
        await _db.CustomRequests.AsNoTracking()
            .Include(r => r.Images)
            .Include(r => r.Quotes).ThenInclude(q => q.VendorProfile)
            .Where(r => r.UserId == userId)
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync();

    public async Task<IReadOnlyList<CustomRequest>> ListOpenAsync() =>
        await _db.CustomRequests.AsNoTracking()
            .Include(r => r.User)
            .Include(r => r.Images)
            .Include(r => r.Quotes)
            .Where(r => r.Status == CustomRequestStatus.Open)
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync();

    public async Task<Guid> CreateAsync(Guid userId, CustomRequest request, IReadOnlyList<string>? imageUrls = null)
    {
        if (string.IsNullOrWhiteSpace(request.Title)) throw new InvalidOperationException("Give the request a title.");
        if (string.IsNullOrWhiteSpace(request.Description)) throw new InvalidOperationException("Describe what you want built.");
        if (request.Width <= 0 || request.Height <= 0) throw new InvalidOperationException("Enter the width and the height in cm.");
        if (string.IsNullOrWhiteSpace(request.DeliveryCity)) throw new InvalidOperationException("The delivery city is required.");
        if (request.BudgetMin is { } min && request.BudgetMax is { } max && min > max)
            throw new InvalidOperationException("The minimum budget is larger than the maximum.");
        if (request.RequiredDate is { } required && required.Date < DateTime.UtcNow.Date)
            throw new InvalidOperationException("The required date is in the past.");

        request.UserId = userId;
        request.Status = CustomRequestStatus.Open;
        request.CreatedAt = DateTime.UtcNow;
        request.Title = request.Title.Trim();
        request.Description = request.Description.Trim();
        request.DeliveryCity = request.DeliveryCity.Trim();

        if (imageUrls is not null)
            foreach (var url in imageUrls.Where(u => !string.IsNullOrWhiteSpace(u)))
                request.Images.Add(new CustomRequestImage { ImageUrl = url });

        _db.CustomRequests.Add(request);
        await _db.SaveChangesAsync();
        return request.Id;
    }

    public async Task<(bool Ok, string? Error)> CloseAsync(Guid requestId, Guid userId)
    {
        var request = await _db.CustomRequests.FirstOrDefaultAsync(r => r.Id == requestId && r.UserId == userId);
        if (request is null) return (false, "Request not found.");
        if (request.Status != CustomRequestStatus.Open) return (false, "This request is already closed.");

        request.Status = CustomRequestStatus.Closed;
        request.ClosedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        return (true, null);
    }
}
