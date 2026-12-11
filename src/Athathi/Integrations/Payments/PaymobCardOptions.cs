namespace Athathi.Integrations.Payments;

/// <summary>
/// Paymob settings (section "Payments:Paymob"). Card payments only.
/// The two SECRETS (ApiKey, HmacSecret) must never be committed: use
///   dotnet user-secrets set "Payments:Paymob:ApiKey" "..."      (development)
///   environment variables Payments__Paymob__ApiKey               (production)
/// </summary>
public class PaymobCardOptions
{
    public const string SectionName = "Payments:Paymob";

    /// <summary>Paymob "Accept" API root.</summary>
    public string BaseUrl { get; set; } = "https://accept.paymob.com/api";

    /// <summary>SECRET. Dashboard > Settings > Account Info > API Key.</summary>
    public string ApiKey { get; set; } = "";

    /// <summary>Id of the ONLINE CARD integration (Dashboard > Developers > Payment Integrations). Wallets are not used.</summary>
    public string CardIntegrationId { get; set; } = "";

    /// <summary>Old setting name, still read so existing user-secrets keep working.</summary>
    public string IntegrationId { get; set; } = "";

    /// <summary>Id of the iframe used to show the hosted card page.</summary>
    public string IframeId { get; set; } = "";

    /// <summary>SECRET. Dashboard > Settings > Account Info > HMAC.</summary>
    public string HmacSecret { get; set; } = "";

    public string Currency { get; set; } = "EGP";

    /// <summary>How long the card page stays valid. Never longer than the stock hold (15 min).</summary>
    public int PaymentKeyExpirationSeconds { get; set; } = 900;

    /// <summary>Paymob requires an e-mail in the billing data; used only when the customer has none.</summary>
    public string FallbackBillingEmail { get; set; } = "no-reply@athathi.com";

    public int RequestTimeoutSeconds { get; set; } = 30;

    public string EffectiveCardIntegrationId =>
        !string.IsNullOrWhiteSpace(CardIntegrationId) ? CardIntegrationId.Trim() : IntegrationId.Trim();

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(ApiKey) &&
        !string.IsNullOrWhiteSpace(HmacSecret) &&
        !string.IsNullOrWhiteSpace(IframeId) &&
        long.TryParse(EffectiveCardIntegrationId, out _);
}
