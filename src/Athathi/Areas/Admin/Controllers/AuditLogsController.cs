using Athathi.Data;
using Athathi.Models.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Athathi.Areas.Admin.Controllers;

// The record of sensitive actions: approvals, refunds, moderation decisions...
[Area("Admin")]
[Authorize(Roles = nameof(UserRole.Admin))]
public class AuditLogsController : Controller
{
    private readonly ApplicationDbContext _db;

    public AuditLogsController(ApplicationDbContext db) => _db = db;

    public async Task<IActionResult> Index()
    {
        var logs = await _db.AuditLogs.AsNoTracking()
            .Include(l => l.User)
            .OrderByDescending(l => l.Timestamp)
            .Take(300)
            .ToListAsync();
        return View(logs);
    }
}
