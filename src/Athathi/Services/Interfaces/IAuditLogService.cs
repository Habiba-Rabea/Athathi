namespace Athathi.Services.Interfaces;

// Records sensitive actions: vendor approval, refunds, price changes, admin sign-ins...
public interface IAuditLogService
{
    Task LogAsync(Guid? userId, string action, string entityName, Guid entityId, string? details = null);
}
