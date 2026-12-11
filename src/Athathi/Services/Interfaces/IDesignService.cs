using Athathi.Models.Entities.AI;

namespace Athathi.Services.Interfaces;

// AI color previews and saved designs.
public interface IDesignService
{
    Task<Guid> GenerateAsync(Guid userId, string inputImageUrl, string colorName, string colorHex);
    Task<DesignGeneration?> GetGenerationAsync(Guid id, Guid userId);
    Task<IReadOnlyList<DesignGeneration>> ListGenerationsAsync(Guid userId, int take = 12);
    Task<Guid> SaveAsync(Guid userId, Guid designGenerationId, string name);
    Task<IReadOnlyList<SavedDesign>> ListSavedAsync(Guid userId);
    Task<bool> DeleteSavedAsync(Guid userId, Guid savedDesignId);
}
