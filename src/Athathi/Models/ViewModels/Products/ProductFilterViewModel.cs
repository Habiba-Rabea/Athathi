namespace Athathi.Models.ViewModels.Products;

// What the visitor typed in the catalog search and filter bar.
public class ProductFilterViewModel
{
    public string? SearchText { get; set; }
    public Guid? CategoryId { get; set; }
    public decimal? MinPrice { get; set; }
    public decimal? MaxPrice { get; set; }
    public int Page { get; set; } = 1;
}
