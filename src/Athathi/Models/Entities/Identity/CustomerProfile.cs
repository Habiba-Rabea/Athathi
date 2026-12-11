namespace Athathi.Models.Entities.Identity;

/// <summary>
/// Extra data that only customers have (profile picture, when the profile was created).
/// One-to-one with ApplicationUser.
/// </summary>
public class CustomerProfile
{
    public Guid Id { get; set; }
    public string? AvatarUrl { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // The account this profile belongs to
    public Guid UserId { get; set; }
    public ApplicationUser User { get; set; } = null!;
}
