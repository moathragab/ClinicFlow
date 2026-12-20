using ClinicFlow.Server.Common.Domain;
using ClinicFlow.Server.Modules.Identity.Domain;

namespace ClinicFlow.Server.Modules.Directory.Domain;

public sealed class Doctor : AuditableEntity
{
    private Doctor() { }

    public Guid UserId { get; private set; }
    public User User { get; private set; } = null!;
    public Guid SpecialtyId { get; private set; }
    public Specialty Specialty { get; private set; } = null!;

    public string FullName { get; private set; } = string.Empty;
    public string FullNameAr { get; private set; } = string.Empty;
    public string Bio { get; private set; } = string.Empty;
    public string BioAr { get; private set; } = string.Empty;
    public string RoomNumber { get; private set; } = string.Empty;
    public decimal ConsultationFee { get; private set; }
    public int YearsExperience { get; private set; }
    public double Rating { get; private set; } = 4.9;
    public int ReviewCount { get; private set; } = 1;
    public string? AvatarUrl { get; private set; }
    public bool IsActive { get; private set; } = true;

    public List<DoctorSchedule> Schedules { get; private set; } = [];

    public static Doctor Create(
        Guid userId,
        Guid specialtyId,
        string fullName,
        string fullNameAr,
        string bio,
        string roomNumber,
        decimal consultationFee,
        int yearsExperience,
        double rating = 4.9,
        int reviewCount = 24,
        string? avatarUrl = null,
        string? bioAr = null)
    {
        if (userId == Guid.Empty) throw new ArgumentException("UserId is required.", nameof(userId));
        if (specialtyId == Guid.Empty) throw new ArgumentException("SpecialtyId is required.", nameof(specialtyId));
        if (consultationFee <= 0) throw new ArgumentOutOfRangeException(nameof(consultationFee));

        return new Doctor
        {
            Id = Guid.CreateVersion7(),
            UserId = userId,
            SpecialtyId = specialtyId,
            FullName = fullName.Trim(),
            FullNameAr = string.IsNullOrWhiteSpace(fullNameAr) ? fullName.Trim() : fullNameAr.Trim(),
            Bio = bio.Trim(),
            BioAr = string.IsNullOrWhiteSpace(bioAr) ? bio.Trim() : bioAr.Trim(),
            RoomNumber = roomNumber.Trim(),
            ConsultationFee = consultationFee,
            YearsExperience = yearsExperience,
            Rating = rating,
            ReviewCount = reviewCount,
            AvatarUrl = avatarUrl,
            IsActive = true,
            CreatedAtUtc = DateTimeOffset.UtcNow
        };
    }

    public void SetActive(bool active)
    {
        IsActive = active;
        UpdatedAtUtc = DateTimeOffset.UtcNow;
    }

    public void UpdateAvatar(string avatarUrl)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(avatarUrl);
        AvatarUrl = avatarUrl.Trim();
        UpdatedAtUtc = DateTimeOffset.UtcNow;
    }

    public void ClearAvatar()
    {
        AvatarUrl = null;
        UpdatedAtUtc = DateTimeOffset.UtcNow;
    }
}
