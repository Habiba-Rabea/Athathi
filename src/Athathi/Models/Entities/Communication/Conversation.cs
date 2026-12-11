using Athathi.Models.Entities.Catalog;
using Athathi.Models.Entities.CustomManufacturing;
using Athathi.Models.Entities.Identity;

namespace Athathi.Models.Entities.Communication;

/// <summary>
/// A chat between a customer and a vendor.
/// </summary>
public class Conversation
{
    public Guid Id { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? LastMessageAt { get; set; }   // Derived: time of the newest message

    // Relationships
    public Guid CustomerId { get; set; }
    public ApplicationUser Customer { get; set; } = null!;
    public Guid VendorProfileId { get; set; }
    public VendorProfile VendorProfile { get; set; } = null!;
    public Guid? ProductId { get; set; }   // Set when the chat is about a product
    public Product? Product { get; set; }
    public Guid? CustomRequestId { get; set; }   // Set when the chat is about a custom request
    public CustomRequest? CustomRequest { get; set; }
    public ICollection<Message> Messages { get; set; } = new List<Message>();
}
