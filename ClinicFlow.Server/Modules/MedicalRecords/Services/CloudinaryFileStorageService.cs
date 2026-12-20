using CloudinaryDotNet;
using CloudinaryDotNet.Actions;

namespace ClinicFlow.Server.Modules.MedicalRecords.Services;

public sealed record UploadedFileResult(string Url, string Provider);

public interface IFileStorageService
{
    Task<UploadedFileResult> UploadAsync(IFormFile file, string folder, string canonicalExtension, bool isPrivate = false, CancellationToken ct = default);
    string? ResolvePrivateFilePath(string storageKey);
    string? ResolvePrivateRemoteUrl(string storageKey);
    void DeleteLocalFile(string? urlOrKey);
    Task DeleteAsync(string? urlOrKey, string? provider = null, CancellationToken ct = default);
}

public sealed class CloudinaryFileStorageService(
    IConfiguration configuration,
    IWebHostEnvironment env,
    ILogger<CloudinaryFileStorageService> logger) : IFileStorageService
{
    private const string CloudinaryPrivatePrefix = "cloudinary-private://";
    private readonly string? _cloudinaryUrl = configuration["Cloudinary:Url"];

    public async Task<UploadedFileResult> UploadAsync(
        IFormFile file,
        string folder,
        string canonicalExtension,
        bool isPrivate = false,
        CancellationToken ct = default)
    {
        var safeFileName = $"{Guid.CreateVersion7():N}{canonicalExtension}";

        if (!string.IsNullOrWhiteSpace(_cloudinaryUrl))
        {
            var cloudinary = new Cloudinary(_cloudinaryUrl) { Api = { Secure = true } };
            await using var stream = file.OpenReadStream();
            var uploadParams = new RawUploadParams
            {
                File = new FileDescription(safeFileName, stream),
                Folder = $"clinicflow/{folder}",
                Type = isPrivate ? "authenticated" : "upload"
            };

            var result = await cloudinary.UploadAsync(uploadParams);
            if (result.Error is not null)
            {
                throw new InvalidOperationException($"Cloudinary upload failed: {result.Error.Message}");
            }

            if (isPrivate && !string.IsNullOrWhiteSpace(result.PublicId))
            {
                return new UploadedFileResult($"{CloudinaryPrivatePrefix}{result.PublicId}", "CloudinaryPrivate");
            }

            return new UploadedFileResult(result.SecureUrl.ToString(), "Cloudinary");
        }

        // Local storage: medical reports are stored privately outside wwwroot to prevent unauthenticated static access
        if (isPrivate)
        {
            var privateRoot = Path.Combine(env.ContentRootPath, "App_Data", "uploads", folder);
            System.IO.Directory.CreateDirectory(privateRoot);
            var privatePath = Path.Combine(privateRoot, safeFileName);
            await using (var fs = File.Create(privatePath))
            {
                await file.CopyToAsync(fs, ct);
            }
            logger.LogInformation("Saved private attachment locally at {Folder}/{File}", folder, safeFileName);
            return new UploadedFileResult($"private://{folder}/{safeFileName}", "Local");
        }

        var publicRoot = Path.Combine(env.ContentRootPath, "wwwroot", "uploads", folder);
        System.IO.Directory.CreateDirectory(publicRoot);
        var fullPath = Path.Combine(publicRoot, safeFileName);

        await using (var fs = File.Create(fullPath))
        {
            await file.CopyToAsync(fs, ct);
        }

        logger.LogInformation("Cloudinary:Url not configured; saved public upload locally at {Folder}/{File}", folder, safeFileName);
        return new UploadedFileResult($"/uploads/{folder}/{safeFileName}", "Local");
    }

    public string? ResolvePrivateFilePath(string storageKey)
    {
        if (string.IsNullOrWhiteSpace(storageKey)) return null;

        if (storageKey.StartsWith("private://", StringComparison.OrdinalIgnoreCase))
        {
            var rel = storageKey["private://".Length..].Replace('/', Path.DirectorySeparatorChar);
            var root = EnsureTrailingSep(Path.GetFullPath(Path.Combine(env.ContentRootPath, "App_Data", "uploads")));
            var full = Path.GetFullPath(Path.Combine(root, rel));
            return full.StartsWith(root, StringComparison.OrdinalIgnoreCase) && File.Exists(full) ? full : null;
        }

        // Backward-compatibility for legacy local uploads previously saved under wwwroot/uploads
        if (storageKey.StartsWith("/uploads/", StringComparison.OrdinalIgnoreCase))
        {
            var rel = storageKey["/uploads/".Length..].Replace('/', Path.DirectorySeparatorChar);
            var root = EnsureTrailingSep(Path.GetFullPath(Path.Combine(env.ContentRootPath, "wwwroot", "uploads")));
            var full = Path.GetFullPath(Path.Combine(root, rel));
            return full.StartsWith(root, StringComparison.OrdinalIgnoreCase) && File.Exists(full) ? full : null;
        }

        return null;
    }

    public string? ResolvePrivateRemoteUrl(string storageKey)
    {
        if (string.IsNullOrWhiteSpace(storageKey) || string.IsNullOrWhiteSpace(_cloudinaryUrl)) return null;
        if (!storageKey.StartsWith(CloudinaryPrivatePrefix, StringComparison.OrdinalIgnoreCase)) return null;

        var publicId = storageKey[CloudinaryPrivatePrefix.Length..];
        var cloudinary = new Cloudinary(_cloudinaryUrl) { Api = { Secure = true } };
        return cloudinary.Api.UrlImgUp
            .ResourceType("raw")
            .Action("authenticated")
            .Signed(true)
            .BuildUrl(publicId);
    }

    public void DeleteLocalFile(string? urlOrKey)
    {
        if (string.IsNullOrWhiteSpace(urlOrKey)) return;
        var path = ResolvePrivateFilePath(urlOrKey);
        if (path is not null)
        {
            try { File.Delete(path); } catch { /* Ignore transient file lock */ }
        }
    }

    public async Task DeleteAsync(string? urlOrKey, string? provider = null, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(urlOrKey)) return;

        if (!string.IsNullOrWhiteSpace(_cloudinaryUrl) &&
            (urlOrKey.StartsWith(CloudinaryPrivatePrefix, StringComparison.OrdinalIgnoreCase) ||
             string.Equals(provider, "Cloudinary", StringComparison.OrdinalIgnoreCase) ||
             string.Equals(provider, "CloudinaryPrivate", StringComparison.OrdinalIgnoreCase) ||
             urlOrKey.Contains("res.cloudinary.com/", StringComparison.OrdinalIgnoreCase)))
        {
            try
            {
                var publicId = ExtractCloudinaryPublicId(urlOrKey);
                if (!string.IsNullOrWhiteSpace(publicId))
                {
                    var cloudinary = new Cloudinary(_cloudinaryUrl) { Api = { Secure = true } };
                    var isAuth = urlOrKey.StartsWith(CloudinaryPrivatePrefix, StringComparison.OrdinalIgnoreCase) ||
                                 string.Equals(provider, "CloudinaryPrivate", StringComparison.OrdinalIgnoreCase);
                    await cloudinary.DestroyAsync(new DeletionParams(publicId)
                    {
                        ResourceType = ResourceType.Raw,
                        Type = isAuth ? "authenticated" : "upload"
                    });
                }
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Failed to delete remote Cloudinary asset {Asset}", urlOrKey);
            }
            return;
        }

        DeleteLocalFile(urlOrKey);
    }

    private static string? ExtractCloudinaryPublicId(string urlOrKey)
    {
        if (urlOrKey.StartsWith(CloudinaryPrivatePrefix, StringComparison.OrdinalIgnoreCase))
        {
            return urlOrKey[CloudinaryPrivatePrefix.Length..];
        }

        if (!Uri.TryCreate(urlOrKey, UriKind.Absolute, out var uri)) return null;
        var marker = "/upload/";
        var idx = uri.AbsolutePath.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
        if (idx < 0) return null;

        var tail = uri.AbsolutePath[(idx + marker.Length)..].TrimStart('/');
        var parts = tail.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length > 1 && parts[0].Length > 1 && parts[0][0] == 'v' && parts[0][1..].All(char.IsDigit))
        {
            tail = string.Join('/', parts[1..]);
        }
        return tail;
    }

    private static string EnsureTrailingSep(string path) =>
        path.EndsWith(Path.DirectorySeparatorChar) ? path : path + Path.DirectorySeparatorChar;
}
