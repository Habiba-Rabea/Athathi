namespace Athathi.Services.Interfaces;

// Outgoing email for notifications. When no SMTP host is configured IsConfigured is false
// and callers skip sending, so the demo keeps working without an account.
public interface IEmailSender
{
    bool IsConfigured { get; }
    Task SendAsync(string to, string subject, string body, CancellationToken cancellationToken = default);
}
