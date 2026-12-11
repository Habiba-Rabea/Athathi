using System.Security.Claims;
using Athathi.Data;
using Athathi.Models.Enums;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;

namespace Athathi.Filters;

// Stops a vendor whose store is not Approved yet from using pages that need a verified store
// (adding products, receiving orders...). They are sent to the Documents page to finish verification.
// Use it with: [ServiceFilter(typeof(VendorVerificationFilter))]
public class VendorVerificationFilter : IAsyncActionFilter
{
    private readonly ApplicationDbContext _db;
    public VendorVerificationFilter(ApplicationDbContext db) => _db = db;

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var idText = context.HttpContext.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(idText, out var userId))
        {
            context.Result = new ChallengeResult();   // not signed in
            return;
        }

        var status = await _db.VendorProfiles
            .Where(v => v.UserId == userId)
            .Select(v => (VendorVerificationStatus?)v.VerificationStatus)
            .FirstOrDefaultAsync();

        if (status != VendorVerificationStatus.Approved)
        {
            context.Result = new RedirectToActionResult("Index", "Documents", new { area = "Vendor" });
            return;
        }

        await next();
    }
}
