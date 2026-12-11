using Athathi.Data;
using Athathi.Models.Entities.System;
using Athathi.Services.Interfaces;

namespace Athathi.Services.Implementations;

public class AuditLogService : IAuditLogService
{
    private readonly ApplicationDbContext _db;
    public AuditLogService(ApplicationDbContext db) => _db = db;

    // details is free text, usually JSON with the old and new values.
    public async Task LogAsync(Guid? userId, string action, string entityName, Guid entityId, string? details = null)
    {
        _db.AuditLogs.Add(new AuditLog { UserId = userId, Action = action, EntityName = entityName, EntityId = entityId, Details = details });
        await _db.SaveChangesAsync();
    }
}
