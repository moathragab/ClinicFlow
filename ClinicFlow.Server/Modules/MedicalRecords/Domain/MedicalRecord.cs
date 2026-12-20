using ClinicFlow.Server.Common.Domain;
using ClinicFlow.Server.Modules.Appointments.Domain;
using ClinicFlow.Server.Modules.Directory.Domain;
using ClinicFlow.Server.Modules.Identity.Domain;

namespace ClinicFlow.Server.Modules.MedicalRecords.Domain;

public sealed class MedicalRecord : AuditableEntity
{
    private MedicalRecord() { }

    public Guid AppointmentId { get; private set; }
    public Appointment Appointment { get; private set; } = null!;
    public Guid PatientId { get; private set; }
    public User Patient { get; private set; } = null!;
    public Guid DoctorId { get; private set; }
    public Doctor Doctor { get; private set; } = null!;

    public string Diagnosis { get; private set; } = string.Empty;
    public string? ClinicalNotes { get; private set; }
    public string? BloodPressure { get; private set; }
    public int? HeartRateBpm { get; private set; }
    public decimal? TemperatureC { get; private set; }

    public List<Prescription> Prescriptions { get; private set; } = [];
    public List<MedicalAttachment> Attachments { get; private set; } = [];

    public static MedicalRecord Create(
        Guid appointmentId,
        Guid patientId,
        Guid doctorId,
        string diagnosis,
        string? clinicalNotes = null,
        string? bloodPressure = null,
        int? heartRateBpm = null,
        decimal? temperatureC = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(diagnosis);

        return new MedicalRecord
        {
            Id = Guid.CreateVersion7(),
            AppointmentId = appointmentId,
            PatientId = patientId,
            DoctorId = doctorId,
            Diagnosis = diagnosis.Trim(),
            ClinicalNotes = string.IsNullOrWhiteSpace(clinicalNotes) ? null : clinicalNotes.Trim(),
            BloodPressure = string.IsNullOrWhiteSpace(bloodPressure) ? null : bloodPressure.Trim(),
            HeartRateBpm = heartRateBpm,
            TemperatureC = temperatureC,
            CreatedAtUtc = DateTimeOffset.UtcNow
        };
    }

    public void UpdateDetails(string diagnosis, string? clinicalNotes, string? bloodPressure, int? heartRateBpm, decimal? temperatureC)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(diagnosis);
        Diagnosis = diagnosis.Trim();
        ClinicalNotes = string.IsNullOrWhiteSpace(clinicalNotes) ? null : clinicalNotes.Trim();
        BloodPressure = string.IsNullOrWhiteSpace(bloodPressure) ? null : bloodPressure.Trim();
        HeartRateBpm = heartRateBpm;
        TemperatureC = temperatureC;
        UpdatedAtUtc = DateTimeOffset.UtcNow;
    }

    public void TouchUpdated() => UpdatedAtUtc = DateTimeOffset.UtcNow;
}

public sealed class Prescription
{
    private Prescription() { }

    public Guid Id { get; private set; }
    public Guid MedicalRecordId { get; private set; }
    public MedicalRecord MedicalRecord { get; private set; } = null!;
    public string MedicationName { get; private set; } = string.Empty;
    public string Dosage { get; private set; } = string.Empty;
    public string Frequency { get; private set; } = string.Empty;
    public int DurationDays { get; private set; }

    public static Prescription Create(Guid medicalRecordId, string medicationName, string dosage, string frequency, int durationDays)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(medicationName);
        ArgumentException.ThrowIfNullOrWhiteSpace(dosage);
        ArgumentException.ThrowIfNullOrWhiteSpace(frequency);
        if (durationDays <= 0) throw new ArgumentOutOfRangeException(nameof(durationDays));

        return new Prescription
        {
            Id = Guid.CreateVersion7(),
            MedicalRecordId = medicalRecordId,
            MedicationName = medicationName.Trim(),
            Dosage = dosage.Trim(),
            Frequency = frequency.Trim(),
            DurationDays = durationDays
        };
    }
}

public sealed class MedicalAttachment
{
    private MedicalAttachment() { }

    public Guid Id { get; private set; }
    public Guid MedicalRecordId { get; private set; }
    public MedicalRecord MedicalRecord { get; private set; } = null!;
    public string FileName { get; private set; } = string.Empty;
    public string ContentType { get; private set; } = string.Empty;
    public long SizeBytes { get; private set; }
    public string Url { get; private set; } = string.Empty;
    public string StorageProvider { get; private set; } = "Cloudinary";
    public DateTimeOffset UploadedAtUtc { get; private set; }

    public static MedicalAttachment Create(
        Guid medicalRecordId,
        string fileName,
        string contentType,
        long sizeBytes,
        string url,
        string storageProvider) => new()
        {
            Id = Guid.CreateVersion7(),
            MedicalRecordId = medicalRecordId,
            FileName = fileName.Trim(),
            ContentType = contentType.Trim(),
            SizeBytes = sizeBytes,
            Url = url,
            StorageProvider = storageProvider,
            UploadedAtUtc = DateTimeOffset.UtcNow
        };
}
