using System.Net;
using System.Net.Mail;
using Athathi.Services.Interfaces;

namespace Athathi.Integrations.Email;

// Free Gmail SMTP: Host smtp.gmail.com, Port 587, User is the full Gmail address and
// Password is a Google App Password (Google Account -> Security -> App passwords).
// Values come from User Secrets (Email:Smtp:User / Email:Smtp:Password / Email:Smtp:From).
// An empty Host disables email and notifications stay in-app only.
public class SmtpEmailSender : IEmailSender
{
    private readonly IConfiguration _config;
    private readonly ILogger<SmtpEmailSender> _logger;

    public SmtpEmailSender(IConfiguration config, ILogger<SmtpEmailSender> logger)
    {
        _config = config;
        _logger = logger;
    }

    public bool IsConfigured => !string.IsNullOrWhiteSpace(_config["Email:Smtp:Host"]);

    public async Task SendAsync(string to, string subject, string body, CancellationToken cancellationToken = default)
    {
        if (!IsConfigured) return;

        var host = _config["Email:Smtp:Host"]!;
        var port = int.TryParse(_config["Email:Smtp:Port"], out var parsed) ? parsed : 587;
        var enableSsl = !bool.TryParse(_config["Email:Smtp:EnableSsl"], out var ssl) || ssl;
        var user = _config["Email:Smtp:User"];
        var password = _config["Email:Smtp:Password"];
        var from = _config["Email:Smtp:From"];
        if (string.IsNullOrWhiteSpace(from)) from = user;

        _logger.LogInformation("Sending notification email via {Host}:{Port} to {To}.", host, port, to);
        using var client = new SmtpClient(host, port)
        {
            EnableSsl = enableSsl,
            Credentials = string.IsNullOrWhiteSpace(user)
                ? CredentialCache.DefaultNetworkCredentials
                : new NetworkCredential(user, password)
        };
        using var mail = new MailMessage(from!, to, subject, body) { IsBodyHtml = false };
        await client.SendMailAsync(mail, cancellationToken);
    }
}
