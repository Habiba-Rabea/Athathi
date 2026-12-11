using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace Athathi.Integrations.Payments;

/// <summary>
/// Paymob "Accept" card flow:
///   1) POST auth/tokens                  -> short-lived auth token (cached)
///   2) POST ecommerce/orders             -> Paymob order id
///   3) POST acceptance/payment_keys      -> payment token (bound to the CARD integration id)
///   4) iframe: acceptance/iframes/{IframeId}?payment_token=...
///   Refund: POST acceptance/void_refund/refund
/// Registered as a singleton (it only keeps the token cache).
/// </summary>
public sealed class PaymobCardService : IPaymobCardService
{
    public const string HttpClientName = "paymob";

    private readonly IHttpClientFactory _factory;
    private readonly PaymobCardOptions _options;
    private readonly ILogger<PaymobCardService> _log;
    private readonly SemaphoreSlim _tokenLock = new(1, 1);
    private string? _authToken;
    private DateTime _authTokenExpiresUtc = DateTime.MinValue;

    public PaymobCardService(IHttpClientFactory factory, IOptions<PaymobCardOptions> options, ILogger<PaymobCardService> log)
    {
        _factory = factory;
        _options = options.Value;
        _log = log;
    }

    public bool IsConfigured => _options.IsConfigured;

    // ───────────────────────── card session ─────────────────────────
    public async Task<PaymobCardSession> CreateCardSessionAsync(PaymobCardSessionRequest request, CancellationToken ct = default)
    {
        EnsureConfigured();
        var cents = ToCents(request.Amount);
        if (cents <= 0) throw new PaymobException("The amount to pay must be greater than zero.");

        var auth = await GetAuthTokenAsync(ct);

        var order = await PostAsync("ecommerce/orders", new
        {
            auth_token = auth,
            delivery_needed = "false",
            amount_cents = cents,
            currency = request.Currency,
            merchant_order_id = request.MerchantOrderId,
            items = Array.Empty<object>()
        }, ct, outcomeUnknownOnFailure: false);
        var paymobOrderId = order.GetProperty("id").GetInt64().ToString(CultureInfo.InvariantCulture);

        var b = request.Billing;
        var key = await PostAsync("acceptance/payment_keys", new
        {
            auth_token = auth,
            amount_cents = cents,
            expiration = Math.Clamp(request.ExpirationSeconds, 60, 3600),
            order_id = paymobOrderId,
            currency = request.Currency,
            integration_id = long.Parse(_options.EffectiveCardIntegrationId, CultureInfo.InvariantCulture), // CARD integration only
            lock_order_when_paid = "true",   // the same Paymob order can never be paid twice
            billing_data = new
            {
                apartment = Na(b.Apartment), email = string.IsNullOrWhiteSpace(b.Email) ? _options.FallbackBillingEmail : b.Email,
                floor = "NA", first_name = Na(b.FirstName), last_name = Na(b.LastName), street = Na(b.Street),
                building = Na(b.Building), phone_number = Na(b.Phone), shipping_method = "NA", postal_code = "NA",
                city = Na(b.City), country = "EG", state = "NA"
            }
        }, ct, outcomeUnknownOnFailure: false);

        var token = key.GetProperty("token").GetString()
                    ?? throw new PaymobException("The payment provider did not return a payment token.");
        var url = $"{_options.BaseUrl.TrimEnd('/')}/acceptance/iframes/{_options.IframeId.Trim()}?payment_token={Uri.EscapeDataString(token)}";
        return new PaymobCardSession(paymobOrderId, token, url);
    }

    // ───────────────────────── refund ─────────────────────────
    public async Task<PaymobRefundResult> RefundAsync(long transactionId, decimal amount, CancellationToken ct = default)
    {
        EnsureConfigured();
        var cents = ToCents(amount);
        if (cents <= 0) return new PaymobRefundResult(false, null, "The refund amount must be greater than zero.", false);

        try
        {
            var auth = await GetAuthTokenAsync(ct);
            var json = await PostAsync("acceptance/void_refund/refund",
                new { auth_token = auth, transaction_id = transactionId, amount_cents = cents }, ct, outcomeUnknownOnFailure: true);

            var success = ReadBool(json, "success");
            var refundId = json.TryGetProperty("id", out var id) && id.ValueKind == JsonValueKind.Number
                ? id.GetInt64().ToString(CultureInfo.InvariantCulture) : null;
            return success
                ? new PaymobRefundResult(true, refundId, null, false)
                : new PaymobRefundResult(false, refundId, "The payment provider declined the refund.", false);
        }
        catch (PaymobException ex)
        {
            // OutcomeUnknown = we do not know whether the money moved: never retry blindly.
            return new PaymobRefundResult(false, null, ex.Message, ex.OutcomeUnknown);
        }
    }

    // ───────────────────────── callback ─────────────────────────
    public PaymobEvent? VerifyCallback(JsonElement body, string? hmac)
        => PaymobWebhook.Parse(body, hmac, _options.HmacSecret);

    // ───────────────────────── plumbing ─────────────────────────
    private async Task<string> GetAuthTokenAsync(CancellationToken ct)
    {
        if (_authToken is not null && DateTime.UtcNow < _authTokenExpiresUtc) return _authToken;

        await _tokenLock.WaitAsync(ct);
        try
        {
            if (_authToken is not null && DateTime.UtcNow < _authTokenExpiresUtc) return _authToken;

            var json = await PostAsync("auth/tokens", new { api_key = _options.ApiKey }, ct, outcomeUnknownOnFailure: false);
            _authToken = json.GetProperty("token").GetString()
                         ?? throw new PaymobException("The payment provider did not return an auth token.");
            _authTokenExpiresUtc = DateTime.UtcNow.AddMinutes(50);   // Paymob tokens live 60 minutes
            return _authToken;
        }
        finally { _tokenLock.Release(); }
    }

    private async Task<JsonElement> PostAsync(string path, object body, CancellationToken ct, bool outcomeUnknownOnFailure)
    {
        var client = _factory.CreateClient(HttpClientName);
        using var content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");
        HttpResponseMessage response;
        try
        {
            response = await client.PostAsync(path, content, ct);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            _log.LogError(ex, "Paymob call {Path} failed before a response arrived", path);
            throw new PaymobException("The payment provider could not be reached. Please try again in a moment.",
                outcomeUnknown: outcomeUnknownOnFailure, ex);
        }

        using (response)
        {
            var text = await response.Content.ReadAsStringAsync(ct);
            if (response.IsSuccessStatusCode)
            {
                try { return JsonDocument.Parse(text).RootElement.Clone(); }
                catch (JsonException ex)
                {
                    throw new PaymobException("The payment provider sent an unreadable answer.", outcomeUnknownOnFailure, ex);
                }
            }

            // Never log the request body (it holds the API key / card integration data), only the answer.
            _log.LogError("Paymob call {Path} returned {Status}: {Body}", path, (int)response.StatusCode, Truncate(text, 500));
            if (response.StatusCode == HttpStatusCode.Unauthorized) _authToken = null;
            var serverSide = (int)response.StatusCode >= 500;
            throw new PaymobException("The payment provider rejected the request.", outcomeUnknownOnFailure && serverSide);
        }
    }

    private void EnsureConfigured()
    {
        if (!_options.IsConfigured)
            throw new PaymobException("Card payment is not available right now.");
    }

    private static bool ReadBool(JsonElement json, string name) =>
        json.TryGetProperty(name, out var v) &&
        (v.ValueKind == JsonValueKind.True ||
         (v.ValueKind == JsonValueKind.String && string.Equals(v.GetString(), "true", StringComparison.OrdinalIgnoreCase)));

    public static long ToCents(decimal amount) => (long)Math.Round(amount * 100m, 0, MidpointRounding.AwayFromZero);
    private static string Na(string? value) => string.IsNullOrWhiteSpace(value) ? "NA" : value.Trim();
    private static string Truncate(string s, int max) => s.Length <= max ? s : s[..max];
}
