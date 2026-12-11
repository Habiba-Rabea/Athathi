using Athathi.Models.Entities.AI;
using Athathi.Models.Entities.Catalog;
using Athathi.Models.Entities.Communication;
using Athathi.Models.Entities.CustomManufacturing;
using Athathi.Models.Entities.Identity;
using Athathi.Models.Entities.Orders;
using Athathi.Models.Entities.Returns;
using Athathi.Models.Entities.ReviewsReports;
using Athathi.Models.Entities.System;
using Athathi.Models.Enums;
using Athathi.Models.ViewModels.Orders;
using Athathi.Models.ViewModels.Products;
using Athathi.Models.ViewModels.Vendor;
using Athathi.Helpers;

namespace Athathi.Services.Interfaces;

// Temporary stock reservations, so the same piece is never sold twice.
public interface IStockService
{
    Task<Guid> ReserveAsync(Guid orderId, Guid productVariantId, int quantity);
    Task ConfirmAsync(Guid reservationId);
    Task ReleaseAsync(Guid reservationId);

    // ── Tracked helpers: they change the reservation and its variant but DO NOT save. ──
    // The caller (PaymentService) saves everything in ONE transaction together with the order and payment.
    // The reservation must be loaded with its ProductVariant.

    /// <summary>Active -> Confirmed. The pieces were already taken off the shelf when the hold was made.</summary>
    void ConfirmHold(StockReservation reservation, DateTime now);

    /// <summary>Active -> Released/Expired and the pieces go back to the shelf.</summary>
    void ReleaseHold(StockReservation reservation, DateTime now, StockReservationStatus finalStatus = StockReservationStatus.Released);

    /// <summary>
    /// A payment arrived after its holds were released. If EVERY line is still in stock they are all taken again and
    /// confirmed; otherwise nothing changes and false is returned (all-or-nothing).
    /// </summary>
    bool TryReactivateHolds(IReadOnlyCollection<StockReservation> reservations, DateTime now);
}
