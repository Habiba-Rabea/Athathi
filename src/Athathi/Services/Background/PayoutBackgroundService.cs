using Athathi.Services.Interfaces;

namespace Athathi.Services.Background;

// After a return window ends nothing else happens on its own, so this job scans the due orders
// and creates their vendor payouts. It runs at start-up and then every Payouts:ScanMinutes (60 by default).
public class PayoutBackgroundService : BackgroundService
{
    private readonly IServiceScopeFactory _scopes;
    private readonly IConfiguration _config;
    private readonly ILogger<PayoutBackgroundService> _log;

    public PayoutBackgroundService(IServiceScopeFactory scopes, IConfiguration config, ILogger<PayoutBackgroundService> log)
    { _scopes = scopes; _config = config; _log = log; }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var minutes = Math.Max(1, _config.GetValue("Payouts:ScanMinutes", 60));
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(minutes));

        do
        {
            try
            {
                using var scope = _scopes.CreateScope();
                var payouts = scope.ServiceProvider.GetRequiredService<IPayoutService>();
                var created = await payouts.GenerateDueAsync(stoppingToken);
                if (created > 0) _log.LogInformation("Created {Count} due vendor payouts.", created);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                _log.LogError(ex, "The payout scan failed. It will run again in {Minutes} minutes.", minutes);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
