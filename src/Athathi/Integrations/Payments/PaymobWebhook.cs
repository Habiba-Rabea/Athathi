using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Athathi.Integrations.Payments;

/// <summary>
/// A verified Paymob callback. Reference = our merchant_order_id ("{checkoutGroupId:N}-{attempt}").
/// For a refund callback TransactionId is the REFUND transaction and ParentTransactionId is the original payment.
/// </summary>
public record PaymobEvent(
    string EventId, string EventType, string Reference, string? TransactionId,
    long AmountCents = 0, string Currency = "", string? ParentTransactionId = null,
    string? PaymobOrderId = null, string? IntegrationId = null, string? FailureReason = null);

// Verifies and reads the transaction callback Paymob sends after a payment.
// Paymob signs the callback with HMAC-SHA512 (the "hmac" query parameter) over these fields, in this exact order:
// amount_cents, created_at, currency, error_occured, has_parent_transaction, id, integration_id, is_3d_secure,
// is_auth, is_capture, is_refunded, is_standalone_payment, is_voided, order.id, owner, pending,
// source_data.pan, source_data.sub_type, source_data.type, success.
public static class PaymobWebhook
{
    private static readonly string[] SignedFields =
    {
        "amount_cents", "created_at", "currency", "error_occured", "has_parent_transaction", "id",
        "integration_id", "is_3d_secure", "is_auth", "is_capture", "is_refunded", "is_standalone_payment",
        "is_voided", "order.id", "owner", "pending", "source_data.pan", "source_data.sub_type",
        "source_data.type", "success"
    };

    // Returns null when the signature is missing or wrong, or the body is not a transaction callback.
    public static PaymobEvent? Parse(JsonElement root, string? hmac, string secret)
    {
        if (string.IsNullOrWhiteSpace(hmac) || string.IsNullOrWhiteSpace(secret)) return null;
        if (!root.TryGetProperty("obj", out var obj) || obj.ValueKind != JsonValueKind.Object) return null;

        var payload = string.Concat(SignedFields.Select(field => ReadField(obj, field)));
        var expected = Convert.ToHexString(HMACSHA512.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(payload)))
            .ToLowerInvariant();
        if (!FixedTimeEquals(expected, hmac.Trim())) return null;

        if (!TryGetTransactionId(obj, out var transactionId)) return null;

        var pending = ReadBool(obj, "pending");
        var success = ReadBool(obj, "success");
        var isRefund = ReadBool(obj, "is_refunded") || ReadBool(obj, "is_voided") ||
            (root.TryGetProperty("type", out var type) && string.Equals(type.GetString(), "REFUND", StringComparison.OrdinalIgnoreCase));

        var eventType = pending ? "payment.pending"
            : isRefund ? (success ? "refund.succeeded" : "refund.failed")
            : success ? "payment.succeeded"
            : "payment.failed";

        var reference = ReadNested(obj, "order", "merchant_order_id");

        long.TryParse(ReadNested(obj, "amount_cents"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var amountCents);
        var parent = ReadNested(obj, "parent_transaction");
        var failure = ReadNested(obj, "data", "message");

        // One id per (transaction, effect): a success and a later refund of the same transaction are two events.
        return new PaymobEvent($"{eventType}:{transactionId}", eventType, reference, transactionId,
            amountCents, ReadNested(obj, "currency"),
            parent.Length > 0 ? parent : null,
            NullIfEmpty(ReadNested(obj, "order", "id")),
            NullIfEmpty(ReadNested(obj, "integration_id")),
            failure.Length > 0 ? failure : null);
    }

    private static string? NullIfEmpty(string value) => value.Length == 0 ? null : value;

    private static string ReadField(JsonElement obj, string path)
    {
        var parts = path.Split('.');
        return parts.Length == 1 ? ReadNested(obj, parts[0]) : ReadNested(obj, parts[0], parts[1]);
    }

    private static string ReadNested(JsonElement obj, params string[] path)
    {
        var current = obj;
        foreach (var part in path)
        {
            if (current.ValueKind != JsonValueKind.Object || !current.TryGetProperty(part, out current))
                return string.Empty;
        }

        return current.ValueKind switch
        {
            JsonValueKind.Null or JsonValueKind.Undefined => string.Empty,
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            JsonValueKind.String => current.GetString() ?? string.Empty,
            _ => current.GetRawText()
        };
    }

    private static bool ReadBool(JsonElement obj, string name) =>
        obj.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.True;

    private static bool TryGetTransactionId(JsonElement obj, out string transactionId)
    {
        transactionId = string.Empty;
        if (!obj.TryGetProperty("id", out var id)) return false;
        transactionId = id.ValueKind switch
        {
            JsonValueKind.Number => id.GetInt64().ToString(CultureInfo.InvariantCulture),
            JsonValueKind.String => id.GetString() ?? string.Empty,
            _ => string.Empty
        };
        return transactionId.Length > 0;
    }

    private static bool FixedTimeEquals(string expectedHex, string actualHex)
    {
        var expected = Encoding.ASCII.GetBytes(expectedHex);
        var actual = Encoding.ASCII.GetBytes(actualHex.ToLowerInvariant());
        return expected.Length == actual.Length && CryptographicOperations.FixedTimeEquals(expected, actual);
    }
}
