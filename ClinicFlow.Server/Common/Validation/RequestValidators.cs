using ClinicFlow.Server.Modules.Appointments.Contracts;
using ClinicFlow.Server.Modules.Appointments.Domain;
using ClinicFlow.Server.Modules.Directory.Contracts;
using ClinicFlow.Server.Modules.Identity.Contracts;
using ClinicFlow.Server.Modules.MedicalRecords.Contracts;
using FluentValidation;

namespace ClinicFlow.Server.Common.Validation;

public sealed class RegisterRequestValidator : AbstractValidator<RegisterRequest>
{
    public RegisterRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(200);
        RuleFor(x => x.FullName).NotEmpty().MinimumLength(2).MaximumLength(160);
        RuleFor(x => x.Password).NotEmpty().MinimumLength(6).MaximumLength(128);
    }
}

public sealed class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(200);
        RuleFor(x => x.Password).NotEmpty().MaximumLength(128);
    }
}

public sealed class GoogleLoginRequestValidator : AbstractValidator<GoogleLoginRequest>
{
    public GoogleLoginRequestValidator()
    {
        RuleFor(x => x.IdToken).NotEmpty().MaximumLength(4096);
    }
}

public sealed class BookAppointmentRequestValidator : AbstractValidator<BookAppointmentRequest>
{
    public BookAppointmentRequestValidator()
    {
        RuleFor(x => x.DoctorId).NotEmpty();
        RuleFor(x => x.StartAtUtc).NotEmpty();
        RuleFor(x => x.Reason).MaximumLength(500);
    }
}

public sealed class UpdateAppointmentStatusRequestValidator : AbstractValidator<UpdateAppointmentStatusRequest>
{
    private static readonly HashSet<string> ValidStatuses =
    [
        AppointmentStatus.Pending,
        AppointmentStatus.Confirmed,
        AppointmentStatus.CheckedIn,
        AppointmentStatus.Completed,
        AppointmentStatus.Cancelled,
        AppointmentStatus.NoShow
    ];

    public UpdateAppointmentStatusRequestValidator()
    {
        RuleFor(x => x.Status)
            .NotEmpty()
            .Must(s => ValidStatuses.Contains(s))
            .WithMessage("Invalid appointment status.");
    }
}

public sealed class UpsertMedicalRecordRequestValidator : AbstractValidator<UpsertMedicalRecordRequest>
{
    public UpsertMedicalRecordRequestValidator()
    {
        RuleFor(x => x.AppointmentId).NotEmpty();
        RuleFor(x => x.Diagnosis).NotEmpty().MinimumLength(3).MaximumLength(1000);
        RuleFor(x => x.ClinicalNotes).MaximumLength(4000);
        RuleFor(x => x.BloodPressure).MaximumLength(32);
        RuleFor(x => x.HeartRateBpm).InclusiveBetween(25, 250).When(x => x.HeartRateBpm.HasValue);
        RuleFor(x => x.TemperatureC).InclusiveBetween(30m, 45m).When(x => x.TemperatureC.HasValue);
        RuleFor(x => x.Prescriptions)
            .Must(list => list is null || list.Count <= 50)
            .WithMessage("Maximum 50 prescriptions per medical record.");
        RuleForEach(x => x.Prescriptions).ChildRules(rx =>
        {
            rx.RuleFor(p => p.MedicationName).NotEmpty().MaximumLength(160);
            rx.RuleFor(p => p.Dosage).NotEmpty().MaximumLength(120);
            rx.RuleFor(p => p.Frequency).NotEmpty().MaximumLength(120);
            rx.RuleFor(p => p.DurationDays).InclusiveBetween(1, 365);
        });
    }
}

public sealed class CreateSpecialtyRequestValidator : AbstractValidator<CreateSpecialtyRequest>
{
    public CreateSpecialtyRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MinimumLength(2).MaximumLength(120);
        RuleFor(x => x.NameAr).MaximumLength(120);
        RuleFor(x => x.Slug).NotEmpty().MinimumLength(2).MaximumLength(80)
            .Matches("^[a-z0-9-]+$").WithMessage("Slug must contain only lowercase letters, numbers, and hyphens.");
    }
}

public sealed class CreateDoctorRequestValidator : AbstractValidator<CreateDoctorRequest>
{
    public CreateDoctorRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(200);
        RuleFor(x => x.FullName).NotEmpty().MinimumLength(2).MaximumLength(160);
        RuleFor(x => x.FullNameAr).MaximumLength(160);
        RuleFor(x => x.Password).NotEmpty().MinimumLength(6).MaximumLength(128);
        RuleFor(x => x.SpecialtyId).NotEmpty();
        RuleFor(x => x.Bio).NotNull().MaximumLength(2000);
        RuleFor(x => x.BioAr).MaximumLength(2000);
        RuleFor(x => x.RoomNumber).NotEmpty().MaximumLength(40);
        RuleFor(x => x.ConsultationFee).GreaterThan(0).LessThanOrEqualTo(10000);
        RuleFor(x => x.YearsExperience).InclusiveBetween(0, 70);
    }
}

public sealed class UpdateScheduleRequestValidator : AbstractValidator<UpdateScheduleRequest>
{
    public UpdateScheduleRequestValidator()
    {
        RuleFor(x => x.Days).NotNull().NotEmpty().Must(days => days.Count <= 7)
            .WithMessage("Schedule must contain 1 to 7 days.");
        RuleFor(x => x.Days)
            .Must(days => days is null || days.Select(d => d.DayOfWeek).Distinct().Count() == days.Count)
            .WithMessage("Duplicate days of week are not allowed.");
        RuleForEach(x => x.Days).ChildRules(day =>
        {
            day.RuleFor(d => d.DayOfWeek).IsInEnum();
            day.RuleFor(d => d.SlotMinutes).InclusiveBetween(10, 120);
            day.RuleFor(d => d.StartTime).NotEmpty()
                .Must(t => TimeOnly.TryParseExact(t, "HH:mm", out _))
                .WithMessage("StartTime must be in HH:mm format.");
            day.RuleFor(d => d.EndTime).NotEmpty()
                .Must(t => TimeOnly.TryParseExact(t, "HH:mm", out _))
                .WithMessage("EndTime must be in HH:mm format.");
            day.RuleFor(d => d)
                .Must(d => !d.IsWorkingDay ||
                    (TimeOnly.TryParseExact(d.StartTime, "HH:mm", out var s) &&
                     TimeOnly.TryParseExact(d.EndTime, "HH:mm", out var e) && e > s))
                .WithMessage("EndTime must be after StartTime on working days.");
        });
    }
}
