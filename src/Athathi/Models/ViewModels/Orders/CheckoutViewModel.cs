using System.ComponentModel.DataAnnotations;

namespace Athathi.Models.ViewModels.Orders;

// The checkout form: who receives the order and where. Payment is always by bank card (Paymob), so there is no method to choose.
public class CheckoutViewModel
{
    public Guid? AddressId { get; set; }   // a saved address, or fill the fields below

    [Required(ErrorMessage = "Recipient name is required."), StringLength(100)]
    public string RecipientName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Recipient phone is required."), Phone]
    public string RecipientPhone { get; set; } = string.Empty;

    [Required(ErrorMessage = "Governorate is required.")]
    [Display(Name = "Governorate")]
    public int? GovernorateId { get; set; }

    [Required, StringLength(100)] public string ShippingCity { get; set; } = string.Empty;
    [Required, StringLength(100)] public string ShippingArea { get; set; } = string.Empty;
    [Required, StringLength(200)] public string ShippingStreet { get; set; } = string.Empty;
    [Required, StringLength(20)] public string ShippingBuilding { get; set; } = string.Empty;
    [StringLength(20)] public string? ShippingApartment { get; set; }
    [StringLength(500)] public string? ShippingDetails { get; set; }

    // The cart cookie, copied here by checkout.js. The server re-reads price and stock; it never trusts this for money.
    public string CartJson { get; set; } = "[]";
}
