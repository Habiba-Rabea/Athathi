namespace Athathi.Services.Interfaces;

// Saves uploaded files. Public images (products, banners) go under wwwroot/uploads and get a normal URL.
// Private files (vendor documents, complaint and chat attachments) go OUTSIDE wwwroot and can only be
// opened through a controller action that checks permissions.
public interface IFileStorageService
{
    Task<(bool Ok, string? Error, string? Url)> SavePublicImageAsync(IFormFile file, string folder);
    Task<(bool Ok, string? Error, string? RelativePath)> SavePrivateAsync(IFormFile file, string folder);
    Stream? OpenPrivate(string relativePath);
    void DeletePrivate(string relativePath);
}
