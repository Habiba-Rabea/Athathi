using Athathi.Data;
using Athathi.Models.Entities.Catalog;
using Athathi.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Athathi.Services.Implementations;

public class CategoryService : ICategoryService
{
    private readonly ApplicationDbContext _db;
    public CategoryService(ApplicationDbContext db) => _db = db;

    // AsNoTracking: we only read, so EF does not need to watch these objects for changes (faster).
    public async Task<IReadOnlyList<Category>> GetAllAsync(bool onlyActive = false) =>
        await _db.Categories.AsNoTracking().Where(c => !onlyActive || c.IsActive).OrderBy(c => c.Name).ToListAsync();

    public Task<Category?> GetAsync(Guid id) => _db.Categories.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id);

    public async Task<Guid> CreateAsync(Category category)
    {
        _db.Categories.Add(category);
        await _db.SaveChangesAsync();
        return category.Id;
    }

    public async Task UpdateAsync(Category category)
    {
        _db.Categories.Update(category);
        await _db.SaveChangesAsync();
    }

    // A category is hidden, never deleted, so products that belong to it keep working.
    public async Task SetActiveAsync(Guid id, bool isActive)
    {
        var category = await _db.Categories.FindAsync(id);
        if (category is null) return;
        category.IsActive = isActive;
        await _db.SaveChangesAsync();
    }
}
