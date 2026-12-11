using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;

namespace Athathi.Controllers;

// Public landing page and the language switch.
public class HomeController : Controller
{
    public IActionResult Index() => View();

    // Saves the chosen language ("en" or "ar") in a cookie, then returns to the page the visitor was on.
    // The request-localization middleware in Program.cs reads this cookie on every request.
    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult SetLanguage(string culture, string? returnUrl = null)
    {
        if (culture is "en" or "ar")
        {
            Response.Cookies.Append(
                CookieRequestCultureProvider.DefaultCookieName,
                CookieRequestCultureProvider.MakeCookieValue(new RequestCulture(culture)),
                new CookieOptions { Expires = DateTimeOffset.UtcNow.AddYears(1), IsEssential = true });
        }

        // Only redirect to local URLs, otherwise attackers could send users to other sites.
        return Url.IsLocalUrl(returnUrl) ? LocalRedirect(returnUrl!) : RedirectToAction(nameof(Index));
    }
}
