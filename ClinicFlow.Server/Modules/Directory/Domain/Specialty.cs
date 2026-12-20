using ClinicFlow.Server.Common.Domain;

namespace ClinicFlow.Server.Modules.Directory.Domain;

public sealed class Specialty : AuditableEntity
{
    private Specialty() { }

    public string Name { get; private set; } = string.Empty;
    public string NameAr { get; private set; } = string.Empty;
    public string Slug { get; private set; } = string.Empty;

    public static Specialty Create(string name, string nameAr, string slug)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(slug);

        return new Specialty
        {
            Id = Guid.CreateVersion7(),
            Name = name.Trim(),
            NameAr = string.IsNullOrWhiteSpace(nameAr) ? name.Trim() : nameAr.Trim(),
            Slug = slug.Trim().ToLowerInvariant(),
            CreatedAtUtc = DateTimeOffset.UtcNow
        };
    }
}
