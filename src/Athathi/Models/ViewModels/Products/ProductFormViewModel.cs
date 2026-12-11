using System.ComponentModel.DataAnnotations;

namespace Athathi.Models.ViewModels.Products;

// The vendor's "add / edit product" form. On create it also collects the first variant,
// because a product without price and stock can't be sold.
public class ProductFormViewModel
{
    public Guid? Id { get; set; }

    [Required(ErrorMessage = "The {0} field is required."), StringLength(200, ErrorMessage = "The field {0} must be a string with a maximum length of {1}."), Display(Name = "Product name")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "The {0} field is required."), StringLength(4000, ErrorMessage = "The field {0} must be a string with a maximum length of {1}."), Display(Name = "Description")]
    public string Description { get; set; } = string.Empty;

    [Required(ErrorMessage = "The {0} field is required."), Display(Name = "Category")]
    public Guid CategoryId { get; set; }

    [Display(Name = "Customizable")]
    public bool IsCustomizable { get; set; }

    // First variant (used only when creating).
    [Display(Name = "SKU")] public string? VariantSku { get; set; }
    [Display(Name = "Color name")] public string? VariantColorName { get; set; }
    [Display(Name = "Color")] public string? VariantColorHex { get; set; } = "#8b5e34";
    [Display(Name = "Width (cm)")] public decimal? VariantWidth { get; set; }
    [Display(Name = "Height (cm)")] public decimal? VariantHeight { get; set; }
    [Display(Name = "Price")] public decimal? VariantPrice { get; set; }
    [Display(Name = "Stock")] public int? VariantStock { get; set; }

    [Display(Name = "Main image")]
    public IFormFile? Image { get; set; }

    public IReadOnlyList<CategoryOptionViewModel> Categories { get; set; } = Array.Empty<CategoryOptionViewModel>();
}
