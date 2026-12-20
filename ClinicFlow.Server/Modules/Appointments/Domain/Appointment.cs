using System.Security.Cryptography;
using ClinicFlow.Server.Common.Domain;
using ClinicFlow.Server.Modules.Directory.Domain;
using ClinicFlow.Server.Modules.Identity.Domain;

namespace ClinicFlow.Server.Modules.Appointments.Domain;

public static class AppointmentStatus
{
    public const string Pending = "Pending";
    public const string Confirmed = "Confirmed";
    public const string CheckedIn = "CheckedIn";
    public const string Completed = "Completed";
    public const string Cancelled = "Cancelled";
    public const string NoShow = "NoShow";
}

public sealed class Appointment : AuditableEntity
{
    private Appointment() { }

    public string Code { get; private set; } = string.Empty;
    public Guid PatientId { get; private set; }
    public User Patient { get; private set; } = null!;
    public Guid DoctorId { get; private set; }
    public Doctor Doctor { get; private set; } = null!;
    public DateTimeOffset StartAtUtc { get; private set; }
    public DateTimeOffset EndAtUtc { get; private set; }
    public string Status { get; private set; } = AppointmentStatus.Confirmed;
    public string? Reason { get; private set; }
    public string CheckInToken { get; private set; } = string.Empty;

    public static Appointment Create(
        Guid patientId,
        Guid doctorId,
        DateTimeOffset startAtUtc,
        int durationMinutes,
        string? reason = null)
    {
        if (patientId == Guid.Empty) throw new ArgumentException("PatientId is required.", nameof(patientId));
        if (doctorId == Guid.Empty) throw new ArgumentException("DoctorId is required.", nameof(doctorId));
        if (durationMinutes <= 0) throw new ArgumentOutOfRangeException(nameof(durationMinutes));

        var id = Guid.CreateVersion7();
        const string alphabet = "23456789ABCDEFGHJKLMNPQRSTUVWXYZ";
        var codeChars = RandomNumberGenerator.GetItems<char>(alphabet, 6);

        return new Appointment
        {
            Id = id,
            Code = $"#CF-{new string(codeChars)}",
            PatientId = patientId,
            DoctorId = doctorId,
            StartAtUtc = startAtUtc.ToUniversalTime(),
            EndAtUtc = startAtUtc.ToUniversalTime().AddMinutes(durationMinutes),
            Status = AppointmentStatus.Confirmed,
            Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim(),
            CheckInToken = $"CF:{id:N}",
            CreatedAtUtc = DateTimeOffset.UtcNow
        };
    }

    public void TransitionTo(string targetStatus)
    {
        var allowed = (Status, targetStatus) switch
        {
            (AppointmentStatus.Pending, AppointmentStatus.Confirmed) => true,
            (AppointmentStatus.Pending, AppointmentStatus.Cancelled) => true,
            (AppointmentStatus.Confirmed, AppointmentStatus.CheckedIn) => true,
            (AppointmentStatus.Confirmed, AppointmentStatus.Cancelled) => true,
            (AppointmentStatus.Confirmed, AppointmentStatus.NoShow) => true,
            (AppointmentStatus.CheckedIn, AppointmentStatus.Completed) => true,
            _ => false
        };

        if (!allowed)
        {
            throw new InvalidOperationException($"Cannot transition appointment from '{Status}' to '{targetStatus}'.");
        }

        Status = targetStatus;
        UpdatedAtUtc = DateTimeOffset.UtcNow;
    }
}
