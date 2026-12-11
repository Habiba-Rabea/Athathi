using Athathi.Models.Entities.Catalog;
using Athathi.Models.Entities.Identity;
using Athathi.Models.Enums;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Athathi.Data;

// Runs once at startup (after `dotnet ef database update`). It makes sure the basics exist:
// the three roles, the first admin account and a few starter categories.
public static class DbInitializer
{
    public static async Task InitializeAsync(IServiceProvider services)
    {
        await SeedRolesAsync(services);
        await SeedAdminAsync(services);
        await SeedCategoriesAsync(services);
    }

    private static async Task SeedRolesAsync(IServiceProvider services)
    {
        var roles = services.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        foreach (var name in Enum.GetNames<UserRole>())
            if (!await roles.RoleExistsAsync(name))
                await roles.CreateAsync(new IdentityRole<Guid>(name));
    }

    // The admin's email and password come from configuration (User Secrets), never from the code:
    //   dotnet user-secrets set "SeedAdmin:Email" "admin@example.com"
    //   dotnet user-secrets set "SeedAdmin:Password" "a-strong-password"
    // If they are missing, no admin is created.
    public static async Task SeedAdminAsync(IServiceProvider services)
    {
        var config = services.GetRequiredService<IConfiguration>();
        var users = services.GetRequiredService<UserManager<ApplicationUser>>();

        var email = config["SeedAdmin:Email"];
        var password = config["SeedAdmin:Password"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password)) return;
        if (await users.FindByEmailAsync(email) is not null) return;

        var admin = new ApplicationUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            FullName = config["SeedAdmin:FullName"] ?? "System Admin"
        };
        var result = await users.CreateAsync(admin, password);
        if (!result.Succeeded)
            throw new InvalidOperationException("Could not create the admin: " + string.Join("; ", result.Errors.Select(e => e.Description)));

        await users.AddToRoleAsync(admin, nameof(UserRole.Admin));
    }

    private static async Task SeedCategoriesAsync(IServiceProvider services)
    {
        var db = services.GetRequiredService<ApplicationDbContext>();
        if (await db.Categories.AnyAsync()) return;

        db.Categories.AddRange(
            new Category { Name = "Bedroom", Description = "Beds, wardrobes and bedside tables." },
            new Category { Name = "Living Room", Description = "Sofas, coffee tables and TV units." },
            new Category { Name = "Office", Description = "Desks, office chairs and shelves." },
            new Category { Name = "Kitchen", Description = "Dining tables, kitchen cabinets and stools." },
            new Category { Name = "Chairs", Description = "Dining, accent and outdoor chairs." });
        await db.SaveChangesAsync();
    }
}
