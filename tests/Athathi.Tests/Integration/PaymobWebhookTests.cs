using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Athathi.Integrations.Payments;
using Athathi.Models.Entities.Orders;
using Athathi.Models.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Athathi.Tests.Integration;

public class PaymobWebhookTests
{
    private const string Secret = "test-hmac-secret";

    [Fact]
    public void Parse_accepts_a_correctly_signed_success_callback()
    {
        var paymentId = Guid.NewGuid();
        var body = $$"""
        {
          "type": "TRANSACTION",
          "obj": {
            "id": 12345, "amount_cents": 5000, "created_at": "2026-12-06T10:00:00.000000",
            "currency": "EGP", "error_occured": false, "has_parent_transaction": false,
            "integration_id": 456, "is_3d_secure": false, "is_auth": false, "is_capture": false,
            "is_refunded": false, "is_standalone_payment": true, "is_voided": false,
            "order": { "id": 99, "merchant_order_id": "{{paymentId}}" },
            "owner": "", "pending": false,
            "source_data": { "pan": "", "sub_type": "", "type": "" },
            "success": true
          }
        }
        """;

        using var document = JsonDocument.Parse(body);
        var hmac = Sign(document.RootElement.GetProperty("obj"));
        var evt = PaymobWebhook.Parse(document.RootElement, hmac, Secret);

        Assert.NotNull(evt);
        Assert.Equal("payment.succeeded", evt!.EventType);
        Assert.Equal(paymentId.ToString(), evt.Reference);
        Assert.Equal("12345", evt.TransactionId);
    }

    [Fact]
    public void Parse_rejects_a_wrong_signature()
    {
        var body = """{ "obj": { "id": 1, "success": true, "pending": false } }""";
        using var document = JsonDocument.Parse(body);

        Assert.Null(PaymobWebhook.Parse(document.RootElement, "deadbeef", Secret));
    }

    [Fact]
    public void Parse_reports_a_refunded_transaction_as_a_refund()
    {
        var body = """
        {
          "type": "TRANSACTION",
          "obj": {
            "id": 7, "amount_cents": 100, "created_at": "", "currency": "EGP", "error_occured": false,
            "has_parent_transaction": true, "integration_id": 1, "is_3d_secure": false, "is_auth": false,
            "is_capture": false, "is_refunded": true, "is_standalone_payment": false, "is_voided": false,
            "order": { "id": 2, "merchant_order_id": "ref" }, "owner": "", "pending": false,
            "source_data": { "pan": "", "sub_type": "", "type": "" }, "success": true
          }
        }
        """;
        using var document = JsonDocument.Parse(body);
        var hmac = Sign(document.RootElement.GetProperty("obj"));

        var evt = PaymobWebhook.Parse(document.RootElement, hmac, Secret);

        Assert.NotNull(evt);
        Assert.Equal("refund.succeeded", evt!.EventType);
    }

    [Fact]
    public void Parse_reads_amount_currency_and_the_paymob_order()
    {
        var body = """
        { "type": "TRANSACTION", "obj": {
            "id": 55, "amount_cents": 155000, "created_at": "2026-12-06T10:00:00", "currency": "EGP", "error_occured": false,
            "has_parent_transaction": false, "integration_id": 456, "is_3d_secure": true, "is_auth": false, "is_capture": false,
            "is_refunded": false, "is_standalone_payment": true, "is_voided": false,
            "order": { "id": 99, "merchant_order_id": "abc-1" }, "owner": "", "pending": false,
            "source_data": { "pan": "2346", "sub_type": "Visa", "type": "card" }, "success": true } }
        """;
        using var document = JsonDocument.Parse(body);
        var evt = PaymobWebhook.Parse(document.RootElement, Sign(document.RootElement.GetProperty("obj")), Secret);
        Assert.NotNull(evt);
        Assert.Equal(155000, evt!.AmountCents);
        Assert.Equal("EGP", evt.Currency);
        Assert.Equal("99", evt.PaymobOrderId);
        Assert.Equal("456", evt.IntegrationId);
    }

    [Fact]
    public void Parse_reports_a_failed_refund()
    {
        var body = """
        { "type": "TRANSACTION", "obj": {
            "id": 8, "amount_cents": 100, "created_at": "", "currency": "EGP", "error_occured": false,
            "has_parent_transaction": true, "parent_transaction": 7, "integration_id": 1, "is_3d_secure": false, "is_auth": false,
            "is_capture": false, "is_refunded": true, "is_standalone_payment": false, "is_voided": false,
            "order": { "id": 2, "merchant_order_id": "x" }, "owner": "", "pending": false,
            "source_data": { "pan": "", "sub_type": "", "type": "" }, "success": false } }
        """;
        using var document = JsonDocument.Parse(body);
        var evt = PaymobWebhook.Parse(document.RootElement, Sign(document.RootElement.GetProperty("obj")), Secret);
        Assert.Equal("refund.failed", evt!.EventType);
        Assert.Equal("7", evt.ParentTransactionId);
    }

    private static string Sign(JsonElement obj)
    {
        string[] fields =
        {
            "amount_cents", "created_at", "currency", "error_occured", "has_parent_transaction", "id",
            "integration_id", "is_3d_secure", "is_auth", "is_capture", "is_refunded", "is_standalone_payment",
            "is_voided", "order.id", "owner", "pending", "source_data.pan", "source_data.sub_type",
            "source_data.type", "success"
        };

        var payload = new StringBuilder();
        foreach (var field in fields)
        {
            var parts = field.Split('.');
            var value = parts.Length == 1 ? Field(obj, parts[0]) : Field(obj, parts[0], parts[1]);
            payload.Append(value);
        }

        return Convert.ToHexString(HMACSHA512.HashData(Encoding.UTF8.GetBytes(Secret), Encoding.UTF8.GetBytes(payload.ToString())))
            .ToLowerInvariant();
    }

    private static string Field(JsonElement element, params string[] path)
    {
        var current = element;
        foreach (var part in path)
            current = current.GetProperty(part);

        return current.ValueKind switch
        {
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            JsonValueKind.String => current.GetString() ?? "",
            JsonValueKind.Null => "",
            _ => current.GetRawText()
        };
    }
}
