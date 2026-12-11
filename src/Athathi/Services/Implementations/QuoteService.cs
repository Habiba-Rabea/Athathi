using Athathi.Data;
using Athathi.Models.Entities.CustomManufacturing;
using Athathi.Models.Enums;
using Athathi.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Athathi.Services.Implementations;

// The vendors' quotes. Accepting one quote rejects the others and closes the request.
public class QuoteService : IQuoteService
{
    private readonly ApplicationDbContext _db;
    private readonly INotificationService _notifications;

    public QuoteService(ApplicationDbContext db, INotificationService notifications)
    { _db = db; _notifications = notifications; }

    public Task<Quote?> GetAsync(Guid id) =>
        _db.Quotes.AsNoTracking()
            .Include(q => q.VendorProfile)
            .Include(q => q.CustomRequest)
            .FirstOrDefaultAsync(q => q.Id == id);

    public async Task<Guid> SubmitAsync(Guid vendorProfileId, Guid customRequestId, Quote quote)
    {
        var request = await _db.CustomRequests.AsNoTracking().FirstOrDefaultAsync(r => r.Id == customRequestId)
            ?? throw new InvalidOperationException("Request not found.");
        if (request.Status != CustomRequestStatus.Open)
            throw new InvalidOperationException("This request is no longer open.");
        if (quote.Price <= 0) throw new InvalidOperationException("Enter a price.");
        if (quote.EstimatedProductionDays is < 1 or > 365) throw new InvalidOperationException("Enter the production time in days.");
        if (quote.ValidUntil.Date < DateTime.UtcNow.Date) throw new InvalidOperationException("The validity date is in the past.");
        if (string.IsNullOrWhiteSpace(quote.AgreedSpecifications)) throw new InvalidOperationException("Write what you will build exactly.");
        if (string.IsNullOrWhiteSpace(quote.ReturnConditions)) throw new InvalidOperationException("Write the return conditions.");

        if (await _db.Quotes.AnyAsync(q => q.CustomRequestId == customRequestId &&
                q.VendorProfileId == vendorProfileId && q.Status == QuoteStatus.Pending))
            throw new InvalidOperationException("You already have a pending quote on this request.");

        quote.CustomRequestId = customRequestId;
        quote.VendorProfileId = vendorProfileId;
        quote.Status = QuoteStatus.Pending;
        quote.CreatedAt = quote.UpdatedAt = DateTime.UtcNow;
        _db.Quotes.Add(quote);
        await _db.SaveChangesAsync();

        await _notifications.NotifyAsync(request.UserId, NotificationType.OrderUpdate,
            "A new quote arrived",
            $"A vendor sent a quote on your request '{request.Title}'.", nameof(Quote), quote.Id);

        return quote.Id;
    }

    public async Task<(bool Ok, string? Error)> AcceptAsync(Guid quoteId, Guid customerId)
    {
        var quote = await _db.Quotes.Include(q => q.CustomRequest)
            .Include(q => q.VendorProfile)
            .FirstOrDefaultAsync(q => q.Id == quoteId);
        if (quote is null || quote.CustomRequest.UserId != customerId) return (false, "Quote not found.");
        if (quote.CustomRequest.Status != CustomRequestStatus.Open) return (false, "This request is already closed.");
        if (quote.Status != QuoteStatus.Pending) return (false, "This quote can't be accepted.");
        if (quote.ValidUntil.Date < DateTime.UtcNow.Date) return (false, "This quote has expired.");

        var now = DateTime.UtcNow;
        quote.Status = QuoteStatus.Accepted;
        quote.AcceptedAt = now;
        quote.UpdatedAt = now;

        var others = await _db.Quotes
            .Where(q => q.CustomRequestId == quote.CustomRequestId && q.Id != quote.Id && q.Status == QuoteStatus.Pending)
            .ToListAsync();
        foreach (var other in others)
        {
            other.Status = QuoteStatus.Rejected;
            other.UpdatedAt = now;
        }

        quote.CustomRequest.Status = CustomRequestStatus.Closed;
        quote.CustomRequest.ClosedAt = now;
        await _db.SaveChangesAsync();

        await _notifications.NotifyAsync(quote.VendorProfile.UserId, NotificationType.OrderUpdate,
            "Your quote was accepted",
            $"The customer accepted your quote on '{quote.CustomRequest.Title}'.",
            nameof(CustomRequest), quote.CustomRequestId);

        return (true, null);
    }

    public async Task<IReadOnlyList<Quote>> ListForRequestAsync(Guid customRequestId) =>
        await _db.Quotes.AsNoTracking()
            .Include(q => q.VendorProfile)
            .Where(q => q.CustomRequestId == customRequestId && q.Status != QuoteStatus.Rejected)
            .OrderBy(q => q.Price)
            .ToListAsync();

    public async Task<IReadOnlyList<Quote>> ListForVendorAsync(Guid vendorProfileId) =>
        await _db.Quotes.AsNoTracking()
            .Include(q => q.CustomRequest)
            .Where(q => q.VendorProfileId == vendorProfileId)
            .OrderByDescending(q => q.CreatedAt)
            .ToListAsync();
}
