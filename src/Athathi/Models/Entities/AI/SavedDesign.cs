using Athathi.Models.Entities.Identity;

namespace Athathi.Models.Entities.AI;

/// <summary>
/// A generated design the user decided to keep.
/// </summary>
public class SavedDesign
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Relationships
    public Guid UserId { get; set; }
    public ApplicationUser User { get; set; } = null!;
    public Guid DesignGenerationId { get; set; }
    public DesignGeneration DesignGeneration { get; set; } = null!;
}
