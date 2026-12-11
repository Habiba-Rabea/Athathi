using Athathi.Data;
using Athathi.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace Athathi.Integrations.AI;

// Runs one saved DesignGeneration job: Pending -> Processing -> Completed or Failed.
// The job row is the single source of truth, so the page can simply show its Status.
public class DesignAIService
{
    private readonly ApplicationDbContext _db;
    private readonly IAIProvider _ai;
    public DesignAIService(ApplicationDbContext db, IAIProvider ai) { _db = db; _ai = ai; }

    public async Task RunAsync(Guid designGenerationId, CancellationToken cancellationToken = default)
    {
        var job = await _db.DesignGenerations.FirstOrDefaultAsync(d => d.Id == designGenerationId, cancellationToken);
        if (job is null || job.Status != DesignGenerationStatus.Pending) return;

        job.Status = DesignGenerationStatus.Processing;
        await _db.SaveChangesAsync(cancellationToken);

        var result = await _ai.RecolorAsync(job.InputImageUrl, job.ColorHex, cancellationToken);
        if (result.Succeeded)
        {
            job.OutputImageUrl = result.OutputImageUrl;
            job.Status = DesignGenerationStatus.Completed;
        }
        else
        {
            job.Status = DesignGenerationStatus.Failed;
            job.ErrorMessage = result.Error;
        }
        await _db.SaveChangesAsync(cancellationToken);
    }
}
