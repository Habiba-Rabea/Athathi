namespace Athathi.Models.Entities.Catalog;

/// <summary>
/// One picture of a product.
/// </summary>
public class ProductImage
{
    public Guid Id { get; set; }
    public string ImageUrl { get; set; } = string.Empty;
    public int DisplayOrder { get; set; }
    public bool IsPrimary { get; set; }   // The main picture shown first

    // Relationships
    public Guid ProductId { get; set; }
    public Product Product { get; set; } = null!;
}
