namespace Athathi.Models.Entities.Catalog;

/// <summary>
/// A product category such as Bedroom or Office.
/// </summary>
public class Category
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;

    // Relationships
    public ICollection<Product> Products { get; set; } = new List<Product>();
}
