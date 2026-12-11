using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace Athathi.Integrations.Shipping;

public record ShipmentCreationResult(bool Succeeded, string? TrackingNumber, string? Error);

// Everything that talks to the shipping company goes through this interface.
public interface IShippingProviderClient
{
    bool IsConfigured { get; }
    string ProviderName { get; }
    Task<ShipmentCreationResult> CreateShipmentAsync(string recipientName, string recipientPhone, string address, string reference);
}

// Sends the shipment to a courier over HTTP. The request is a small, normalized JSON body
// ({ reference, recipient: { name, phone }, address }), and the reply may carry the tracking number
// as trackingNumber, data.trackingNumber or id. That fits couriers/aggregators that accept this shape,
// and keeps the rest of the site independent from any single company.
// Keys come from User Secrets ("Shipping:ApiKey"), never from the code.
//   Shipping:BaseUrl, Shipping:CreateShipmentPath (default /shipments), Shipping:ProviderName,
//   Shipping:AuthScheme (default Bearer; set it to empty to send the raw key).
public class ShippingProviderClient : IShippingProviderClient
{
    private readonly IConfiguration _config;
    private readonly HttpClient _http;

    public ShippingProviderClient(IConfiguration config, HttpClient http) { _config = config; _http = http; }

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(_config["Shipping:ApiKey"]) &&
        !string.IsNullOrWhiteSpace(_config["Shipping:BaseUrl"]);

    public string ProviderName => _config["Shipping:ProviderName"] ?? "The courier";

    public async Task<ShipmentCreationResult> CreateShipmentAsync(
        string recipientName, string recipientPhone, string address, string reference)
    {
        if (!IsConfigured) return new ShipmentCreationResult(false, null, "The shipping provider is not configured.");

        try
        {
            var path = _config["Shipping:CreateShipmentPath"] ?? "/shipments";
            var url = _config["Shipping:BaseUrl"]!.TrimEnd('/') + "/" + path.TrimStart('/');

            using var request = new HttpRequestMessage(HttpMethod.Post, url)
            {
                Content = JsonContent.Create(new
                {
                    reference,
                    recipient = new { name = recipientName, phone = recipientPhone },
                    address
                })
            };

            var key = _config["Shipping:ApiKey"]!;
            var scheme = _config["Shipping:AuthScheme"] ?? "Bearer";
            request.Headers.Authorization = string.IsNullOrWhiteSpace(scheme)
                ? new AuthenticationHeaderValue(key)
                : new AuthenticationHeaderValue(scheme, key);

            using var response = await _http.SendAsync(request);
            var body = await response.Content.ReadAsStringAsync();
            if (!response.IsSuccessStatusCode)
                return new ShipmentCreationResult(false, null, "The courier refused the shipment request.");

            using var document = JsonDocument.Parse(body);
            var tracking = FindTrackingNumber(document.RootElement);
            return string.IsNullOrWhiteSpace(tracking)
                ? new ShipmentCreationResult(false, null, "The courier did not return a tracking number.")
                : new ShipmentCreationResult(true, tracking, null);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            return new ShipmentCreationResult(false, null, "The courier did not answer. Please try again.");
        }
    }

    private static string? FindTrackingNumber(JsonElement root)
    {
        if (TryString(root, "trackingNumber", out var tracking)) return tracking;
        if (root.TryGetProperty("data", out var data))
        {
            if (TryString(data, "trackingNumber", out tracking)) return tracking;
            if (TryString(data, "id", out var dataId)) return dataId;
        }
        return TryString(root, "id", out var id) ? id : null;
    }

    private static bool TryString(JsonElement element, string name, out string? value)
    {
        value = null;
        if (!element.TryGetProperty(name, out var property)) return false;
        value = property.ValueKind switch
        {
            JsonValueKind.String => property.GetString(),
            JsonValueKind.Number => property.GetRawText(),
            _ => null
        };
        return !string.IsNullOrWhiteSpace(value);
    }
}
