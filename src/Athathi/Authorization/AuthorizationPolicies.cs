using Athathi.Models.Enums;

namespace Athathi.Authorization;

// One named policy per role. Use them like: [Authorize(Policy = AuthorizationPolicies.AdminOnly)]
// A policy is a rule with a name, so the rule lives in one place instead of being repeated on every controller.
public static class AuthorizationPolicies
{
    public const string AdminOnly = "AdminOnly";
    public const string VendorOnly = "VendorOnly";
    public const string CustomerOnly = "CustomerOnly";

    public static IServiceCollection AddAppAuthorization(this IServiceCollection services)
    {
        services.AddAuthorizationBuilder()
            .AddPolicy(AdminOnly, p => p.RequireRole(nameof(UserRole.Admin)))
            .AddPolicy(VendorOnly, p => p.RequireRole(nameof(UserRole.Vendor)))
            .AddPolicy(CustomerOnly, p => p.RequireRole(nameof(UserRole.Customer)));
        return services;
    }
}
