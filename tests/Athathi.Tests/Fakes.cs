using System.Text.Json;
using Athathi.Integrations.Payments;
using Athathi.Models.Entities.Orders;
using Athathi.Models.Entities.System;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.FileProviders;
using Athathi.Models.Enums;
using Athathi.Services.Interfaces;

namespace Athathi.Tests;

public class FakeNotifications : INotificationService
{
    public List<(Guid UserId, NotificationType Type, string Title, string Message)> Sent { get; } = new();

    public Task NotifyAsync(Guid userId, NotificationType type, string title, string message,
        string? relatedEntityType = null, Guid? relatedEntityId = null)
    {
        Sent.Add((userId, type, title, message));
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<Notification>> ListAsync(Guid userId, int take = 50) =>
        Task.FromResult<IReadOnlyList<Notification>>(Array.Empty<Notification>());

    public Task<int> CountUnreadAsync(Guid userId) => Task.FromResult(0);

    public Task MarkReadAsync(Guid notificationId, Guid userId) => Task.CompletedTask;
}

/// <summary>Paymob stand-in: no network, records what the code asked for.</summary>
public class FakePaymob : IPaymobCardService
{
    public bool IsConfigured { get; set; } = true;
    public List<PaymobCardSessionRequest> Sessions { get; } = new();
    public List<(long Transaction, decimal Amount)> Refunds { get; } = new();
    public PaymobRefundResult RefundResult { get; set; } = new(true, "REFUND-1", null, false);

    public Task<PaymobCardSession> CreateCardSessionAsync(PaymobCardSessionRequest request, CancellationToken ct = default)
    {
        Sessions.Add(request);
        return Task.FromResult(new PaymobCardSession("777", "tok", "https://accept.paymob.com/api/acceptance/iframes/1?payment_token=tok"));
    }

    public Task<PaymobRefundResult> RefundAsync(long transactionId, decimal amount, CancellationToken ct = default)
    {
        Refunds.Add((transactionId, amount));
        return Task.FromResult(RefundResult);
    }

    public PaymobEvent? VerifyCallback(JsonElement body, string? hmac) => null;
}

/// <summary>Records the refunds the payment code asks for (the real RefundService is tested separately).</summary>
public class FakeRefunds : IRefundService
{
    public List<(Guid PaymentId, string Transaction, decimal Amount, string Reason)> Extra { get; } = new();

    public Task<Guid> CreateAsync(Guid returnRequestId, decimal amount, string reason) => Task.FromResult(Guid.NewGuid());
    public Task<RefundStatus> ProcessAsync(Guid refundId) => Task.FromResult(RefundStatus.Completed);
    public Task<IReadOnlyList<Refund>> ListAsync(Guid returnRequestId) => Task.FromResult<IReadOnlyList<Refund>>(Array.Empty<Refund>());
    public Task<bool> ApplyGatewayCallbackAsync(string refundTransactionId, string? parentTransactionId, long amountCents, bool success) => Task.FromResult(false);

    public Task<bool> RefundExtraAsync(Guid paymentId, string transactionId, decimal amount, string reason, bool markPaymentRefunded)
    {
        Extra.Add((paymentId, transactionId, amount, reason));
        return Task.FromResult(true);
    }
}

public class TestHostEnvironment(string name = "Development") : IHostEnvironment
{
    public string EnvironmentName { get; set; } = name;
    public string ApplicationName { get; set; } = "Athathi.Tests";
    public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
    public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
}
