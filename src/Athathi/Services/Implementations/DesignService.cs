using Athathi.Data;
using Athathi.Models.Entities.AI;
using Athathi.Models.Enums;
using Athathi.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Athathi.Services.Implementations;

// The AI color previews. The job itself is run by DesignAIService (the provider is behind IAIProvider).
public class DesignService : IDesignService
{
    private readonly ApplicationDbContext _db;
    public DesignService(ApplicationDbContext db) => _db = db;

    public async Task<Guid> GenerateAsync(Guid userId, string inputImageUrl, string colorName, string colorHex)
    {
        if (string.IsNullOrWhiteSpace(inputImageUrl)) throw new InvalidOperationException("Upload a photo first.");
        var hex = colorHex?.Trim() ?? "";
        if (hex.Length != 7 || !hex.StartsWith('#')) throw new InvalidOperationException("The color has to be a hex value, for example #8b5e34.");
        if (string.IsNullOrWhiteSpace(colorName)) throw new InvalidOperationException("Give the color a name.");

        var job = new DesignGeneration
        {
            UserId = userId,
            InputImageUrl = inputImageUrl,
            SelectedColorName = colorName.Trim(),
            ColorHex = hex
        };
        _db.DesignGenerations.Add(job);
        await _db.SaveChangesAsync();
        return job.Id;
    }

    public async Task<DesignGeneration?> GetGenerationAsync(Guid id, Guid userId) =>
        await _db.DesignGenerations.AsNoTracking()
            .FirstOrDefaultAsync(d => d.Id == id && d.UserId == userId);

    public async Task<IReadOnlyList<DesignGeneration>> ListGenerationsAsync(Guid userId, int take = 12) =>
        await _db.DesignGenerations.AsNoTracking()
            .Where(d => d.UserId == userId)
            .OrderByDescending(d => d.CreatedAt)
            .Take(take)
            .ToListAsync();

    public async Task<Guid> SaveAsync(Guid userId, Guid designGenerationId, string name)
    {
        var job = await _db.DesignGenerations.FirstOrDefaultAsync(d => d.Id == designGenerationId && d.UserId == userId)
            ?? throw new InvalidOperationException("The design was not found.");
        if (job.Status != DesignGenerationStatus.Completed || string.IsNullOrWhiteSpace(job.OutputImageUrl))
            throw new InvalidOperationException("Only a finished design can be saved.");

        var existing = await _db.SavedDesigns.FirstOrDefaultAsync(s => s.UserId == userId && s.DesignGenerationId == designGenerationId);
        if (existing is not null)
        {
            existing.Name = string.IsNullOrWhiteSpace(name) ? existing.Name : name.Trim();
            await _db.SaveChangesAsync();
            return existing.Id;
        }

        var saved = new SavedDesign
        {
            UserId = userId,
            DesignGenerationId = designGenerationId,
            Name = string.IsNullOrWhiteSpace(name) ? job.SelectedColorName : name.Trim()
        };
        _db.SavedDesigns.Add(saved);
        await _db.SaveChangesAsync();
        return saved.Id;
    }

    public async Task<IReadOnlyList<SavedDesign>> ListSavedAsync(Guid userId) =>
        await _db.SavedDesigns.AsNoTracking()
            .Include(s => s.DesignGeneration)
            .Where(s => s.UserId == userId)
            .OrderByDescending(s => s.CreatedAt)
            .ToListAsync();

    public async Task<bool> DeleteSavedAsync(Guid userId, Guid savedDesignId)
    {
        var saved = await _db.SavedDesigns.FirstOrDefaultAsync(s => s.Id == savedDesignId && s.UserId == userId);
        if (saved is null) return false;
        _db.SavedDesigns.Remove(saved);
        await _db.SaveChangesAsync();
        return true;
    }
}
