namespace ClinicFlow.Server.Common.Security;

public sealed record ValidatedUpload(string CanonicalExtension, string ContentType, string SafeDisplayName);

public static class FileUploadValidator
{
    private static readonly Dictionary<string, (string Extension, string ContentType)> ImageMap = new(StringComparer.OrdinalIgnoreCase)
    {
        [".jpg"] = (".jpg", "image/jpeg"),
        [".jpeg"] = (".jpg", "image/jpeg"),
        [".png"] = (".png", "image/png"),
        [".webp"] = (".webp", "image/webp")
    };

    private static readonly Dictionary<string, (string Extension, string ContentType)> MedicalMap = new(StringComparer.OrdinalIgnoreCase)
    {
        [".jpg"] = (".jpg", "image/jpeg"),
        [".jpeg"] = (".jpg", "image/jpeg"),
        [".png"] = (".png", "image/png"),
        [".webp"] = (".webp", "image/webp"),
        [".pdf"] = (".pdf", "application/pdf")
    };

    public static async Task<(ValidatedUpload? Result, string? Error)> ValidateImageAsync(
        IFormFile file,
        long maxBytes,
        CancellationToken ct = default) =>
        await ValidateCoreAsync(file, maxBytes, ImageMap, "Only JPEG, PNG, and WebP images are allowed.", ct);

    public static async Task<(ValidatedUpload? Result, string? Error)> ValidateMedicalAttachmentAsync(
        IFormFile file,
        long maxBytes,
        CancellationToken ct = default) =>
        await ValidateCoreAsync(file, maxBytes, MedicalMap, "Only PDF, JPEG, PNG, and WebP files are allowed.", ct);

    private static async Task<(ValidatedUpload? Result, string? Error)> ValidateCoreAsync(
        IFormFile file,
        long maxBytes,
        Dictionary<string, (string Extension, string ContentType)> allowMap,
        string typeError,
        CancellationToken ct)
    {
        if (file.Length <= 0 || file.Length > maxBytes)
        {
            return (null, $"File must be between 1 byte and {maxBytes / (1024 * 1024)} MB.");
        }

        var rawName = Path.GetFileName(file.FileName ?? string.Empty).Trim();
        var ext = Path.GetExtension(rawName);
        if (string.IsNullOrWhiteSpace(ext) || !allowMap.TryGetValue(ext, out var expected))
        {
            return (null, typeError);
        }

        var header = new byte[12];
        await using var stream = file.OpenReadStream();
        var read = await stream.ReadAsync(header.AsMemory(0, header.Length), ct);
        if (!MatchesMagicBytes(expected.Extension, header, read))
        {
            return (null, "File contents do not match the declared file type.");
        }

        var safeDisplay = SanitizeDisplayName(rawName, expected.Extension);
        return (new ValidatedUpload(expected.Extension, expected.ContentType, safeDisplay), null);
    }

    private static bool MatchesMagicBytes(string canonicalExt, byte[] header, int read) =>
        canonicalExt switch
        {
            ".png" => read >= 8 &&
                      header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47 &&
                      header[4] == 0x0D && header[5] == 0x0A && header[6] == 0x1A && header[7] == 0x0A,
            ".jpg" => read >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF,
            ".webp" => read >= 12 &&
                       header[0] == 'R' && header[1] == 'I' && header[2] == 'F' && header[3] == 'F' &&
                       header[8] == 'W' && header[9] == 'E' && header[10] == 'B' && header[11] == 'P',
            ".pdf" => read >= 5 &&
                      header[0] == '%' && header[1] == 'P' && header[2] == 'D' && header[3] == 'F' && header[4] == '-',
            _ => false
        };

    private static string SanitizeDisplayName(string rawName, string canonicalExt)
    {
        var baseName = Path.GetFileNameWithoutExtension(rawName);
        var cleanChars = baseName
            .Where(ch => !char.IsControl(ch) && ch is not ('/' or '\\' or '?' or '#' or '%' or '"' or '<' or '>'))
            .Take(120)
            .ToArray();
        var clean = new string(cleanChars).Trim();
        return string.IsNullOrWhiteSpace(clean) ? $"file{canonicalExt}" : $"{clean}{canonicalExt}";
    }
}
