using Athathi.Data;
using Athathi.Models.Entities.Orders;
using Athathi.Models.Enums;
using Athathi.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Athathi.Services.Implementations;

// Temporary holds on stock. A hold lowers the variant's stock immediately (so two buyers can't take the
// same last piece), and is either confirmed when the payment succeeds or released when it fails or expires.
public class StockService : IStockService
{
    private readonly ApplicationDbContext _db;
    public StockService(ApplicationDbContext db) => _db = db;

    public async Task<Guid> ReserveAsync(Guid orderId, Guid productVariantId, int quantity)
    {
        if (quantity <= 0) throw new InvalidOperationException("The quantity has to be at least 1.");

        var variant = await _db.ProductVariants.FirstOrDefaultAsync(v => v.Id == productVariantId)
            ?? throw new InvalidOperationException("This variant no longer exists.");
        if (variant.StockQuantity < quantity)
            throw new InvalidOperationException($"Only {variant.StockQuantity} piece(s) of {variant.ColorName} are left.");

        variant.StockQuantity -= quantity;
        var reservation = new StockReservation
        {
            OrderId = orderId,
            ProductVariantId = productVariantId,
            Quantity = quantity,
            Status = StockReservationStatus.Active
        };
        _db.StockReservations.Add(reservation);

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            // Another purchase changed the same variant at the same moment.
            throw new InvalidOperationException("The stock changed while you were checking out. Please try again.");
        }
        return reservation.Id;
    }

    public async Task ConfirmAsync(Guid reservationId)
    {
        var reservation = await _db.StockReservations.FirstOrDefaultAsync(r => r.Id == reservationId);
        if (reservation is null || reservation.Status != StockReservationStatus.Active) return;

        reservation.Status = StockReservationStatus.Confirmed;
        reservation.ConfirmedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
    }

    public async Task ReleaseAsync(Guid reservationId)
    {
        var reservation = await _db.StockReservations.Include(r => r.ProductVariant)
            .FirstOrDefaultAsync(r => r.Id == reservationId);
        if (reservation is null || reservation.Status != StockReservationStatus.Active) return;

        reservation.ProductVariant.StockQuantity += reservation.Quantity;   // put the pieces back
        reservation.Status = StockReservationStatus.Released;
        reservation.ReleasedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
    }

    public void ConfirmHold(StockReservation reservation, DateTime now)
    {
        if (reservation.Status != StockReservationStatus.Active) return;
        reservation.Status = StockReservationStatus.Confirmed;
        reservation.ConfirmedAt = now;
    }

    public void ReleaseHold(StockReservation reservation, DateTime now,
        StockReservationStatus finalStatus = StockReservationStatus.Released)
    {
        if (reservation.Status != StockReservationStatus.Active) return;
        reservation.ProductVariant.StockQuantity += reservation.Quantity;   // put the pieces back
        reservation.Status = finalStatus;
        reservation.ReleasedAt = now;
    }

    public bool TryReactivateHolds(IReadOnlyCollection<StockReservation> reservations, DateTime now)
    {
        if (reservations.Count == 0) return false;
        if (reservations.Any(r => r.Status is not (StockReservationStatus.Released or StockReservationStatus.Expired)))
            return false;

        // All-or-nothing: check every variant first (a variant can appear in more than one hold).
        var needed = reservations.GroupBy(r => r.ProductVariantId)
            .Select(g => (Variant: g.First().ProductVariant, Quantity: g.Sum(r => r.Quantity)));
        if (needed.Any(n => n.Variant.StockQuantity < n.Quantity)) return false;

        foreach (var reservation in reservations)
        {
            reservation.ProductVariant.StockQuantity -= reservation.Quantity;
            reservation.Status = StockReservationStatus.Confirmed;
            reservation.ConfirmedAt = now;
            reservation.ReleasedAt = null;
        }
        return true;
    }
}
