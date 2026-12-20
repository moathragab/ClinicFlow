namespace ClinicFlow.Server.Modules.MedicalRecords.Contracts;

public sealed record PrescriptionInput(string MedicationName, string Dosage, string Frequency, int DurationDays);

public sealed record UpsertMedicalRecordRequest(
    Guid AppointmentId,
    string Diagnosis,
    string? ClinicalNotes,
    string? BloodPressure,
    int? HeartRateBpm,
    decimal? TemperatureC,
    List<PrescriptionInput>? Prescriptions);

public sealed record PrescriptionDto(Guid Id, string MedicationName, string Dosage, string Frequency, int DurationDays);

public sealed record MedicalAttachmentDto(Guid Id, string FileName, string ContentType, long SizeBytes, string Url, string StorageProvider, DateTimeOffset UploadedAtUtc);

public sealed record MedicalRecordDto(
    Guid Id,
    Guid AppointmentId,
    string AppointmentCode,
    Guid PatientId,
    string PatientName,
    Guid DoctorId,
    string DoctorName,
    string SpecialtyName,
    string Diagnosis,
    string? ClinicalNotes,
    string? BloodPressure,
    int? HeartRateBpm,
    decimal? TemperatureC,
    DateTimeOffset CreatedAtUtc,
    List<PrescriptionDto> Prescriptions,
    List<MedicalAttachmentDto> Attachments,
    DateTimeOffset? UpdatedAtUtc = null);
