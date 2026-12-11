using System.Text.RegularExpressions;
using Athathi.Helpers;
using Athathi.Services.Interfaces;

namespace Athathi.Services.Implementations;

public class FileStorageService : IFileStorageService
{
    private readonly IWebHostEnvironment _env;
    public FileStorageService(IWebHostEnvironment env) => _env = env;

    private string PrivateRoot => Path.Combine(_env.ContentRootPath, "PrivateUploads");

    public async Task<(bool Ok, string? Error, string? Url)> SavePublicImageAsync(IFormFile file, string folder)
    {
        var check = FileValidator.ValidateImage(file);
        if (!check.Ok) return (false, check.Error, null);

        var dir = Path.Combine(_env.WebRootPath, "uploads", SafeFolder(folder));
        Directory.CreateDirectory(dir);
        var name = NewFileName(file);
        await using (var stream = File.Create(Path.Combine(dir, name)))
            await file.CopyToAsync(stream);

        return (true, null, $"/uploads/{SafeFolder(folder)}/{name}");
    }

    public async Task<(bool Ok, string? Error, string? RelativePath)> SavePrivateAsync(IFormFile file, string folder)
    {
        var check = FileValidator.ValidateDocument(file);
        if (!check.Ok) return (false, check.Error, null);

        var dir = Path.Combine(PrivateRoot, SafeFolder(folder));
        Directory.CreateDirectory(dir);
        var name = NewFileName(file);
        await using (var stream = File.Create(Path.Combine(dir, name)))
            await file.CopyToAsync(stream);

        return (true, null, Path.Combine(SafeFolder(folder), name));
    }

    // Returns null when the file does not exist or the path tries to escape the private folder ("../").
    public Stream? OpenPrivate(string relativePath)
    {
        var full = ResolvePrivate(relativePath);
        return full is not null && File.Exists(full) ? File.OpenRead(full) : null;
    }

    public void DeletePrivate(string relativePath)
    {
        var full = ResolvePrivate(relativePath);
        if (full is not null && File.Exists(full)) File.Delete(full);
    }

    private string? ResolvePrivate(string relativePath)
    {
        var root = Path.GetFullPath(PrivateRoot) + Path.DirectorySeparatorChar;
        var full = Path.GetFullPath(Path.Combine(PrivateRoot, relativePath));
        return full.StartsWith(root, StringComparison.OrdinalIgnoreCase) ? full : null;
    }

    // The stored name is a new random id, so uploads can never overwrite each other or carry a harmful name.
    private static string NewFileName(IFormFile file) => Guid.NewGuid().ToString("N") + Path.GetExtension(file.FileName).ToLowerInvariant();

    private static string SafeFolder(string folder) =>
        Regex.IsMatch(folder, "^[a-zA-Z0-9_-]+$") ? folder : throw new ArgumentException("Invalid folder name.", nameof(folder));
}
