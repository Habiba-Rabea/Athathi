namespace Athathi.Helpers;

// Checks an uploaded file before we store it: it must not be empty, must not be too big,
// must have an allowed extension, and its first bytes must really match that type
// (so a renamed .exe cannot pass as a .jpg).
public static class FileValidator
{
    private const long MaxImageBytes = 5 * 1024 * 1024;       // 5 MB
    private const long MaxDocumentBytes = 10 * 1024 * 1024;   // 10 MB

    public static (bool Ok, string? Error) ValidateImage(IFormFile file) =>
        Validate(file, new[] { ".jpg", ".jpeg", ".png", ".webp" }, MaxImageBytes);

    public static (bool Ok, string? Error) ValidateDocument(IFormFile file) =>
        Validate(file, new[] { ".pdf", ".jpg", ".jpeg", ".png" }, MaxDocumentBytes);

    private static (bool Ok, string? Error) Validate(IFormFile file, string[] allowed, long maxBytes)
    {
        if (file is null || file.Length == 0) return (false, "The file is empty.");
        if (file.Length > maxBytes) return (false, $"The file is larger than {maxBytes / 1024 / 1024} MB.");

        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!allowed.Contains(ext)) return (false, $"Only these file types are allowed: {string.Join(", ", allowed)}.");

        return MatchesSignature(file, ext) ? (true, null) : (false, "The file content does not match its type.");
    }

    // The browser needs a content type to show or download a file correctly.
    public static string ContentTypeOf(string fileName) =>
        new Microsoft.AspNetCore.StaticFiles.FileExtensionContentTypeProvider().TryGetContentType(fileName, out var type)
            ? type : "application/octet-stream";

    // Reads the first 12 bytes and compares them with the known "magic numbers" of each type.
    private static bool MatchesSignature(IFormFile file, string ext)
    {
        var head = new byte[12];
        using var stream = file.OpenReadStream();
        var read = stream.Read(head, 0, head.Length);
        if (read < 4) return false;

        return ext switch
        {
            ".jpg" or ".jpeg" => head[0] == 0xFF && head[1] == 0xD8 && head[2] == 0xFF,
            ".png" => head[0] == 0x89 && head[1] == 0x50 && head[2] == 0x4E && head[3] == 0x47,
            ".pdf" => head[0] == 0x25 && head[1] == 0x50 && head[2] == 0x44 && head[3] == 0x46,
            ".webp" => read >= 12 && head[0] == 0x52 && head[1] == 0x49 && head[2] == 0x46 && head[3] == 0x46
                                  && head[8] == 0x57 && head[9] == 0x45 && head[10] == 0x42 && head[11] == 0x50,
            _ => false
        };
    }
}
