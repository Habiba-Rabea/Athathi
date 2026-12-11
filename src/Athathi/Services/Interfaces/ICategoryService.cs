using Athathi.Models.Entities.Catalog;

namespace Athathi.Services.Interfaces;

// Product categories: list them for customers, manage them for the admin.
public interface ICategoryService
{
    Task<IReadOnlyList<Category>> GetAllAsync(bool onlyActive = false);
    Task<Category?> GetAsync(Guid id);
    Task<Guid> CreateAsync(Category category);
    Task UpdateAsync(Category category);
    Task SetActiveAsync(Guid id, bool isActive);
}
