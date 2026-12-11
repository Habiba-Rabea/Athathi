using Microsoft.AspNetCore.Mvc;

namespace Athathi.Controllers;

// Friendly error page. Program.cs sends unhandled errors here in production.
public class ErrorController : Controller
{
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Index() => View("Error");
}
