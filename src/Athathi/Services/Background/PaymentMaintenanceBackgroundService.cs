using Athathi.Services.Interfaces;

namespace Athathi.Services.Background;

/// <summary>
/// Keeps card payments honest, every minute:
///  - unpaid orders whose stock hold ended are cancelled and the pieces go back to the shelf;
///  - (every 10th minute) payments that arrived but could not be fulfilled are refunded to the card.
/// Safe to run on several instances: every step re-checks the database state and the reservation RowVersion decides races.
/// </summary>
public class PaymentMaintenanceBackgroundService : BackgroundService
{
    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<PaymentMaintenanceBackgroundService> _log;

    public PaymentMaintenanceBackgroundService(IServiceScopeFactory scopes, ILogger<PaymentMaintenanceBackgroundService> log)
    { _scopes = scopes; _log = log; }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
        var tick = 0;
        do
        {
            tick++;
            try
            {
                using var scope = _scopes.CreateScope();
                var payments = scope.ServiceProvider.GetRequiredService<IPaymentService>();

                var expired = await payments.ExpireUnpaidOrdersAsync();
                if (expired > 0) _log.LogInformation("Cancelled {Count} unpaid order(s) and released their stock.", expired);

                if (tick % 10 == 0)
                {
                    var refunded = await payments.RefundUnfulfilledPaymentsAsync();
                    if (refunded > 0) _log.LogInformation("Refunded {Count} payment(s) that could not be fulfilled.", refunded);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                _log.LogError(ex, "The payment maintenance job failed. It will run again in a minute.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
