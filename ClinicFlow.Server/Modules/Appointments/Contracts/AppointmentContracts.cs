namespace ClinicFlow.Server.Modules.Appointments.Contracts;

public sealed record TimeSlotDto(DateTimeOffset StartAtUtc, DateTimeOffset EndAtUtc, string Label, bool IsAvailable);

public sealed record BookAppointmentRequest(Guid DoctorId, DateTimeOffset StartAtUtc, string? Reason);

public sealed record UpdateAppointmentStatusRequest(string Status);

public sealed record AppointmentDto(
    Guid Id,
    string Code,
    Guid PatientId,
    string PatientName,
    string PatientEmail,
    Guid DoctorId,
    string DoctorName,
    string DoctorNameAr,
    string SpecialtyName,
    string RoomNumber,
    decimal ConsultationFee,
    DateTimeOffset StartAtUtc,
    DateTimeOffset EndAtUtc,
    string Status,
    string? Reason,
    string CheckInToken,
    DateTimeOffset CreatedAtUtc);
