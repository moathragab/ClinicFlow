using ClinicFlow.Server.Common.Domain;

namespace ClinicFlow.Server.Modules.Identity.Domain;

public static class ClinicRoles
{
    public const string Patient = "Patient";
    public const string Doctor = "Doctor";
    public const string Admin = "Admin";
}

public sealed class User : AuditableEntity
{
    private User() { }

    public string Email { get; private set; } = string.Empty;
    public string FullName { get; private set; } = string.Empty;
    public string Role { get; private set; } = ClinicRoles.Patient;
    public string? PasswordHash { get; private set; }
    public string? GoogleSubjectId { get; private set; }
    public bool IsActive { get; private set; } = true;

    public static User Create(string email, string fullName, string role, string? passwordHash = null, string? googleSubjectId = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(email);
        ArgumentException.ThrowIfNullOrWhiteSpace(fullName);
        ArgumentException.ThrowIfNullOrWhiteSpace(role);

        return new User
        {
            Id = Guid.CreateVersion7(),
            Email = email.Trim().ToLowerInvariant(),
            FullName = fullName.Trim(),
            Role = role,
            PasswordHash = passwordHash,
            GoogleSubjectId = googleSubjectId,
            IsActive = true,
            CreatedAtUtc = DateTimeOffset.UtcNow
        };
    }

    public void UpdatePasswordHash(string newPasswordHash)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(newPasswordHash);
        PasswordHash = newPasswordHash;
        UpdatedAtUtc = DateTimeOffset.UtcNow;
    }

    public void LinkGoogle(string googleSubjectId)
    {
        if (string.IsNullOrWhiteSpace(GoogleSubjectId))
        {
            GoogleSubjectId = googleSubjectId;
            UpdatedAtUtc = DateTimeOffset.UtcNow;
        }
    }

    public void UpdateProfile(string fullName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fullName);
        FullName = fullName.Trim();
        UpdatedAtUtc = DateTimeOffset.UtcNow;
    }
}
