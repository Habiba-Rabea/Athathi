namespace Athathi.Models.Enums;

/// <summary>Progress of one AI recolor job. Final values are confirmed per module.</summary>
public enum DesignGenerationStatus
{
    Pending,
    Processing,
    Completed,
    Failed,
}
