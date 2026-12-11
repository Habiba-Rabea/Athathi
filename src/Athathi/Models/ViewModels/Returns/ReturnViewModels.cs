namespace Athathi.Models.ViewModels.Returns;

// The return form: pick a delivered order, say why, and choose the pieces and quantities.
public class ReturnCreateViewModel
{
    public Guid OrderId { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public IReadOnlyList<ReturnOrderOptionViewModel> Orders { get; set; } = Array.Empty<ReturnOrderOptionViewModel>();
}

public class ReturnOrderOptionViewModel
{
    public Guid Id { get; set; }
    public string OrderNumber { get; set; } = string.Empty;
    public string VendorName { get; set; } = string.Empty;
    public DateTime DeliveredAt { get; set; }
    public DateTime? WindowEndsAt { get; set; }
    public IReadOnlyList<ReturnItemOptionViewModel> Items { get; set; } = Array.Empty<ReturnItemOptionViewModel>();
}

public class ReturnItemOptionViewModel
{
    public Guid OrderItemId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Variant { get; set; } = string.Empty;
    public int OrderedQuantity { get; set; }
}
