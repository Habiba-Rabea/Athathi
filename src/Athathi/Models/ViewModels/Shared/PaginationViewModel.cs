namespace Athathi.Models.ViewModels.Shared;

// Page numbers for any list (products, orders...). The paging links in the views are built from this.
public class PaginationViewModel
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 12;
    public int TotalCount { get; set; }

    public int TotalPages => PageSize <= 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);
    public bool HasPrevious => Page > 1;
    public bool HasNext => Page < TotalPages;
}
