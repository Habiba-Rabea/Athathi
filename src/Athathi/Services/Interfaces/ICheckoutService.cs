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

// Turns the cart into orders (one order per vendor) inside one transaction.
public interface ICheckoutService
{
    Task<IReadOnlyList<Guid>> PlaceOrderAsync(Guid customerId, CheckoutViewModel model);

    /// <summary>
    /// The checkout page: cart lines re-read from the database (never trusted from the cookie), saved addresses and
    /// the shipping cost. When <paramref name="form"/> is null the form is pre-filled from the customer's profile.
    /// </summary>
    Task<CheckoutPageViewModel> BuildPageAsync(Guid customerId, string? cartJson, CheckoutViewModel? form);
}
