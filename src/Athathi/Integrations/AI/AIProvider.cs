using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Athathi.Integrations.AI;

// The result of one AI recolor request.
public record AIRecolorResult(bool Succeeded, string? OutputImageUrl, string? Error);

// Everything that talks to the AI service goes through this interface, so the real provider can be swapped
// (or faked in tests) without touching the rest of the code.
public interface IAIProvider
{
    Task<AIRecolorResult> RecolorAsync(string inputImageUrl, string colorHex, CancellationToken cancellationToken = default);
}

// Three providers sit behind the same interface:
//   Cloudflare Workers AI (free tier, no card): AI:Cloudflare:AccountId and AI:Cloudflare:ApiToken.
//     Uses FLUX.2 klein (AI:Cloudflare:Model) which edits the uploaded photo, about 125 neurons per image
//     against 10,000 free neurons per day. Picked automatically when both values exist.
//   Google Gemini (text is free, image generation needs billing): AI:ApiKey and optional AI:Gemini:Model
//     (default gemini-2.5-flash-image), AI:Gemini:BaseUrl. Picked when the key does not start with "sk-".
//   OpenAI-compatible image editor: POST {AI:BaseUrl}/images/edits with AI:Model (default gpt-image-1),
//     picked when the key starts with "sk-".
// AI:Provider ("cloudflare" / "gemini" / "openai") forces one. Keys come from User Secrets, never from the
// code. When nothing is configured the demo keeps the original photo and the result page layers the chosen
// color on it.
public class AIProvider : IAIProvider
{
    private const long MaxInputBytes = 20 * 1024 * 1024;

    private readonly IConfiguration _config;
    private readonly IHttpClientFactory _httpFactory;
    private readonly IWebHostEnvironment _env;

    public AIProvider(IConfiguration config, IHttpClientFactory httpFactory, IWebHostEnvironment env)
    { _config = config; _httpFactory = httpFactory; _env = env; }

    public async Task<AIRecolorResult> RecolorAsync(string inputImageUrl, string colorHex, CancellationToken cancellationToken = default)
    {
        if (!IsConfigured)
        {
            // Demo without a provider: keep the original photo. The result page layers the chosen color on it,
            // so the customer still sees the idea of the preview.
            return new AIRecolorResult(true, inputImageUrl, null);
        }

        if (!Regex.IsMatch(colorHex ?? "", "^#?[0-9a-fA-F]{6}$"))
            return new AIRecolorResult(false, null, "The color has to be written as a hex value, for example #8b5e34.");

        try
        {
            var input = await LoadInputAsync(inputImageUrl, cancellationToken);
            if (input.Error is not null) return new AIRecolorResult(false, null, input.Error);

            return Provider switch
            {
                "cloudflare" => await RecolorWithCloudflareAsync(input, colorHex!, cancellationToken),
                "gemini" => await RecolorWithGeminiAsync(input, colorHex!, cancellationToken),
                _ => await RecolorWithOpenAiAsync(input, colorHex!, cancellationToken)
            };
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new AIRecolorResult(false, null, "The AI provider took too long to answer. Please try again.");
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or IOException)
        {
            return new AIRecolorResult(false, null, "The AI provider could not be reached. Please try again.");
        }
    }

    private bool IsConfigured => Provider is not "none";

    private string Provider
    {
        get
        {
            var forced = _config["AI:Provider"];
            if (!string.IsNullOrWhiteSpace(forced)) return forced.Trim().ToLowerInvariant();

            if (!string.IsNullOrWhiteSpace(_config["AI:Cloudflare:AccountId"]) &&
                !string.IsNullOrWhiteSpace(_config["AI:Cloudflare:ApiToken"]))
                return "cloudflare";

            var key = _config["AI:ApiKey"];
            if (string.IsNullOrWhiteSpace(key)) return "none";
            // OpenAI-style keys start with "sk-"; everything else is a Gemini key.
            return key.StartsWith("sk-", StringComparison.Ordinal) ? "openai" : "gemini";
        }
    }

    // Cloudflare Workers AI runs FLUX.2 klein through one multipart endpoint: the photo goes in as
    // input_image_0 and the edited photo comes back as base64.
    private async Task<AIRecolorResult> RecolorWithCloudflareAsync(
        (byte[]? Bytes, string? ContentType, string? FileName, string? Error) input,
        string colorHex, CancellationToken cancellationToken)
    {
        var accountId = _config["AI:Cloudflare:AccountId"];
        var token = _config["AI:Cloudflare:ApiToken"];
        if (string.IsNullOrWhiteSpace(accountId) || string.IsNullOrWhiteSpace(token))
            return new AIRecolorResult(false, null, "The Cloudflare AI account is not configured.");

        var model = _config["AI:Cloudflare:Model"] ?? "@cf/black-forest-labs/flux-2-klein-4b";
        using var form = new MultipartFormDataContent();
        form.Add(new StringContent(BuildPrompt(colorHex)), "prompt");
        var steps = _config["AI:Cloudflare:Steps"];
        if (!string.IsNullOrWhiteSpace(steps)) form.Add(new StringContent(steps), "steps");

        var image = new ByteArrayContent(input.Bytes!);
        image.Headers.ContentType = new MediaTypeHeaderValue(input.ContentType!);
        form.Add(image, "input_image_0", input.FileName!);

        var http = _httpFactory.CreateClient("ai");
        using var request = new HttpRequestMessage(HttpMethod.Post,
            $"https://api.cloudflare.com/client/v4/accounts/{accountId}/ai/run/{model}") { Content = form };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        using var response = await http.SendAsync(request, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
            return new AIRecolorResult(false, null, ReadCloudflareError(body) ?? "The AI provider refused the request.");

        return await SaveCloudflareResultAsync(body, cancellationToken);
    }

    private async Task<AIRecolorResult> SaveCloudflareResultAsync(string body, CancellationToken cancellationToken)
    {
        using var document = JsonDocument.Parse(body);
        var root = document.RootElement;

        if (root.TryGetProperty("success", out var success) && success.ValueKind == JsonValueKind.False)
            return new AIRecolorResult(false, null, ReadCloudflareError(body) ?? "The AI provider refused the request.");

        if (!root.TryGetProperty("result", out var result) || result.ValueKind != JsonValueKind.Object ||
            !result.TryGetProperty("image", out var image) || image.ValueKind != JsonValueKind.String)
            return new AIRecolorResult(false, null, "The AI provider returned no image.");

        var bytes = Convert.FromBase64String(image.GetString()!);
        var mediaType = bytes.Length > 2 && bytes[0] == 0xFF && bytes[1] == 0xD8 ? "image/jpeg" : "image/png";
        return await SaveBytesAsync(bytes, mediaType, cancellationToken);
    }

    private static string? ReadCloudflareError(string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            if (document.RootElement.TryGetProperty("errors", out var errors) &&
                errors.ValueKind == JsonValueKind.Array && errors.GetArrayLength() > 0 &&
                errors[0].TryGetProperty("message", out var message) && message.ValueKind == JsonValueKind.String)
                return "The AI provider rejected the photo: " + message.GetString();
        }
        catch (JsonException)
        {
            // Not a JSON error body.
        }
        return null;
    }

    private async Task<AIRecolorResult> RecolorWithOpenAiAsync(
        (byte[]? Bytes, string? ContentType, string? FileName, string? Error) input,
        string colorHex, CancellationToken cancellationToken)
    {
        var model = _config["AI:Model"] ?? "gpt-image-1";
        using var form = new MultipartFormDataContent();
        form.Add(new StringContent(model), "model");
        form.Add(new StringContent(BuildPrompt(colorHex)), "prompt");

        var size = _config["AI:Size"];
        if (!string.IsNullOrWhiteSpace(size)) form.Add(new StringContent(size), "size");
        if (model.StartsWith("dall-e", StringComparison.OrdinalIgnoreCase))
            form.Add(new StringContent("b64_json"), "response_format");

        var image = new ByteArrayContent(input.Bytes!);
        image.Headers.ContentType = new MediaTypeHeaderValue(input.ContentType!);
        form.Add(image, "image", input.FileName!);

        var http = _httpFactory.CreateClient("ai");
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{BaseUrl()}/images/edits") { Content = form };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _config["AI:ApiKey"]);

        using var response = await http.SendAsync(request, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
            return new AIRecolorResult(false, null, ReadError(body) ?? "The AI provider refused the request.");

        return await SaveOpenAiResultAsync(body, cancellationToken);
    }

    // Gemini gets the photo inline (base64), so local uploads work without a public URL.
    private async Task<AIRecolorResult> RecolorWithGeminiAsync(
        (byte[]? Bytes, string? ContentType, string? FileName, string? Error) input,
        string colorHex, CancellationToken cancellationToken)
    {
        var model = _config["AI:Gemini:Model"] ?? "gemini-2.5-flash-image";
        var baseUrl = (_config["AI:Gemini:BaseUrl"] ?? "https://generativelanguage.googleapis.com/v1beta").TrimEnd('/');

        var payload = new
        {
            contents = new[]
            {
                new
                {
                    role = "user",
                    parts = new object[]
                    {
                        new { text = BuildPrompt(colorHex) },
                        new { inlineData = new { mimeType = input.ContentType, data = Convert.ToBase64String(input.Bytes!) } }
                    }
                }
            },
            generationConfig = new { responseModalities = new[] { "TEXT", "IMAGE" } }
        };

        var http = _httpFactory.CreateClient("ai");
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{baseUrl}/models/{model}:generateContent")
        {
            Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json")
        };
        request.Headers.TryAddWithoutValidation("x-goog-api-key", _config["AI:ApiKey"]);

        using var response = await http.SendAsync(request, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            // Gemini image generation has no free quota, so a 429 here means "not available" rather than
            // "wait a minute". Point the admin to the free Cloudflare provider instead of dumping the raw body.
            if ((int)response.StatusCode == 429)
                return new AIRecolorResult(false, null,
                    "Gemini image generation is not included in the free tier. Use the Cloudflare provider or enable billing.");
            return new AIRecolorResult(false, null, ReadError(body) ?? "The AI provider refused the request.");
        }

        return await SaveGeminiResultAsync(body, cancellationToken);
    }

    private async Task<AIRecolorResult> SaveGeminiResultAsync(string body, CancellationToken cancellationToken)
    {
        using var document = JsonDocument.Parse(body);
        var root = document.RootElement;

        if (root.TryGetProperty("candidates", out var candidates) && candidates.ValueKind == JsonValueKind.Array)
        {
            foreach (var candidate in candidates.EnumerateArray())
            {
                if (!candidate.TryGetProperty("content", out var content) ||
                    !content.TryGetProperty("parts", out var parts) || parts.ValueKind != JsonValueKind.Array)
                    continue;

                foreach (var part in parts.EnumerateArray())
                {
                    if (!part.TryGetProperty("inlineData", out var inline) || inline.ValueKind != JsonValueKind.Object)
                        continue;
                    if (!inline.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.String)
                        continue;

                    var mime = inline.TryGetProperty("mimeType", out var type) ? type.GetString() : "image/png";
                    return await SaveBytesAsync(Convert.FromBase64String(data.GetString()!), mime, cancellationToken);
                }
            }
        }

        // Blocked requests carry the reason in promptFeedback instead of an image.
        if (root.TryGetProperty("promptFeedback", out var feedback) &&
            feedback.TryGetProperty("blockReason", out var block) && block.ValueKind == JsonValueKind.String)
            return new AIRecolorResult(false, null, $"The AI provider blocked this photo ({block.GetString()}).");

        return new AIRecolorResult(false, null, "The AI provider returned no image.");
    }

    private async Task<AIRecolorResult> SaveOpenAiResultAsync(string body, CancellationToken cancellationToken)
    {
        using var document = JsonDocument.Parse(body);
        if (!document.RootElement.TryGetProperty("data", out var data) || data.GetArrayLength() == 0)
            return new AIRecolorResult(false, null, "The AI provider returned no image.");

        var first = data[0];
        if (first.TryGetProperty("b64_json", out var b64) && b64.ValueKind == JsonValueKind.String)
            return await SaveBytesAsync(Convert.FromBase64String(b64.GetString()!), "image/png", cancellationToken);

        if (first.TryGetProperty("url", out var url) && url.ValueKind == JsonValueKind.String)
        {
            var http = _httpFactory.CreateClient("download");
            var bytes = await http.GetByteArrayAsync(url.GetString(), cancellationToken);
            return await SaveBytesAsync(bytes, "image/png", cancellationToken);
        }

        return new AIRecolorResult(false, null, "The AI provider returned no image.");
    }

    private async Task<AIRecolorResult> SaveBytesAsync(byte[] bytes, string? mediaType, CancellationToken cancellationToken)
    {
        var folder = Path.Combine(_env.WebRootPath, "uploads", "designs");
        Directory.CreateDirectory(folder);
        var fileName = $"ai-{Guid.NewGuid():N}.{ExtensionFor(mediaType ?? "image/png")}";
        await File.WriteAllBytesAsync(Path.Combine(folder, fileName), bytes, cancellationToken);
        return new AIRecolorResult(true, $"/uploads/designs/{fileName}", null);
    }

    private async Task<(byte[]? Bytes, string? ContentType, string? FileName, string? Error)> LoadInputAsync(
        string inputImageUrl, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(inputImageUrl)) return (null, null, null, "The photo is missing.");

        if (inputImageUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            inputImageUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            var http = _httpFactory.CreateClient("download");
            using var response = await http.GetAsync(inputImageUrl, cancellationToken);
            if (!response.IsSuccessStatusCode) return (null, null, null, "The photo could not be downloaded.");
            if (response.Content.Headers.ContentLength > MaxInputBytes)
                return (null, null, null, "The photo is too large. Use one under 20 MB.");
            var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
            var type = response.Content.Headers.ContentType?.MediaType ?? "image/png";
            return (bytes, type, "input." + ExtensionFor(type), null);
        }

        var root = Path.GetFullPath(_env.WebRootPath) + Path.DirectorySeparatorChar;
        var relative = inputImageUrl.Split('?')[0].TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
        var full = Path.GetFullPath(Path.Combine(_env.WebRootPath, relative));
        if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase) || !File.Exists(full))
            return (null, null, null, "The uploaded photo was not found.");

        var info = new FileInfo(full);
        if (info.Length > MaxInputBytes) return (null, null, null, "The photo is too large. Use one under 20 MB.");

        var contentType = info.Extension.ToLowerInvariant() switch
        {
            ".jpg" or ".jpeg" => "image/jpeg",
            ".webp" => "image/webp",
            _ => "image/png"
        };
        return (await File.ReadAllBytesAsync(full, cancellationToken), contentType, "input" + info.Extension.ToLowerInvariant(), null);
    }

    private string BuildPrompt(string colorHex)
    {
        var color = colorHex.StartsWith('#') ? colorHex : "#" + colorHex;
        var template = _config["AI:PromptTemplate"] ??
            "Recolor the main furniture piece in this photo to {color}. Keep its exact shape, material texture, " +
            "lighting, shadows, background and camera angle unchanged. Only change the furniture color. " +
            "Return a photorealistic photo.";
        return template.Replace("{color}", color);
    }

    private string BaseUrl() => (_config["AI:BaseUrl"] ?? "https://api.openai.com/v1").TrimEnd('/');

    private static string ExtensionFor(string mediaType) => mediaType switch
    {
        "image/jpeg" => "jpg",
        "image/webp" => "webp",
        _ => "png"
    };

    private static string? ReadError(string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            if (document.RootElement.TryGetProperty("error", out var error) &&
                error.TryGetProperty("message", out var message) && message.ValueKind == JsonValueKind.String)
                return "The AI provider rejected the photo: " + message.GetString();
        }
        catch (JsonException)
        {
            // Not a JSON error body.
        }
        return null;
    }
}
