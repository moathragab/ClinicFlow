namespace ClinicFlow.Server.Modules.Directory.Contracts;

public sealed record SpecialtyDto(Guid Id, string Name, string NameAr, string Slug, int ActiveDoctorCount);

public sealed record DoctorDto(
    Guid Id,
    Guid UserId,
    Guid SpecialtyId,
    string SpecialtyName,
    string SpecialtyNameAr,
    string FullName,
    string FullNameAr,
    string Bio,
    string BioAr,
    string RoomNumber,
    decimal ConsultationFee,
    int YearsExperience,
    double Rating,
    int ReviewCount,
    string? AvatarUrl,
    bool IsActive);

public sealed record CreateSpecialtyRequest(string Name, string? NameAr, string Slug);

public sealed record CreateDoctorRequest(
    string Email,
    string FullName,
    string? FullNameAr,
    string Password,
    Guid SpecialtyId,
    string Bio,
    string RoomNumber,
    decimal ConsultationFee,
    int YearsExperience,
    string? BioAr = null);

public sealed record DoctorScheduleDto(
    DayOfWeek DayOfWeek,
    string StartTime,
    string EndTime,
    int SlotMinutes,
    bool IsWorkingDay);

public sealed record UpdateScheduleRequest(List<DoctorScheduleDto> Days);

public sealed record ClinicPulseDto(
    int ActiveDoctors,
    int ActiveSpecialties,
    string TargetDate,
    int TotalSlots,
    int BookedSlots,
    int AvailableSlots,
    int OccupancyPercent,
    string LoadLevel);
