using Athathi.Models.Entities.Identity;
using Athathi.Models.Enums;

namespace Athathi.Models.Entities.AI;

/// <summary>
/// One AI recolor job: the uploaded photo, the chosen color and the result.
/// </summary>
public class DesignGeneration
{
    public Guid Id { get; set; }
    public string InputImageUrl { get; set; } = string.Empty;
    public string? OutputImageUrl { get; set; }   // Empty until the AI finishes
    public string SelectedColorName { get; set; } = string.Empty;
    public string ColorHex { get; set; } = string.Empty;
    public DesignGenerationStatus Status { get; set; } = DesignGenerationStatus.Pending;
    public string? ErrorMessage { get; set; }   // Filled when the job fails
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Relationships
    public Guid UserId { get; set; }
    public ApplicationUser User { get; set; } = null!;
    public ICollection<SavedDesign> SavedDesigns { get; set; } = new List<SavedDesign>();
}
