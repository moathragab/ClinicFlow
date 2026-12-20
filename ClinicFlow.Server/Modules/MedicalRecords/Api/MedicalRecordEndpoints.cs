using System.Security.Claims;
using ClinicFlow.Server.Common.Data;
using ClinicFlow.Server.Common.Security;
using ClinicFlow.Server.Common.Validation;
using ClinicFlow.Server.Modules.Appointments.Domain;
using ClinicFlow.Server.Modules.Identity.Domain;
using ClinicFlow.Server.Modules.MedicalRecords.Contracts;
using ClinicFlow.Server.Modules.MedicalRecords.Domain;
using ClinicFlow.Server.Modules.MedicalRecords.Services;
using ClinicFlow.Server.Modules.Notifications.Domain;
using ClinicFlow.Server.Modules.Realtime;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ClinicFlow.Server.Modules.MedicalRecords.Api;

public static class MedicalRecordEndpoints
{
    public static IEndpointRouteBuilder MapMedicalRecordEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/records")
            .WithTags("MedicalRecords")
            .RequireAuthorization()
            .AddEndpointFilter(async (ctx, next) =>
            {
                ctx.HttpContext.Response.Headers["Cache-Control"] = "no-store, private";
                ctx.HttpContext.Response.Headers["Pragma"] = "no-cache";
                return await next(ctx);
            });

        group.MapGet("/my", GetMyRecords).RequireAuthorization("PatientOnly");
        group.MapGet("/doctor-portal", GetDoctorRecords).RequireAuthorization("DoctorOnly");
        group.MapGet("/by-appointment/{appointmentId:guid}", GetRecordByAppointment).RequireAuthorization("DoctorOnly");
        group.MapGet("/{id:guid}", GetRecordById);
        group.MapGet("/{id:guid}/attachments/{attachmentId:guid}/download", DownloadAttachment);
        group.MapPost("/", UpsertRecord).AddEndpointFilter<ValidationFilter<UpsertMedicalRecordRequest>>().RequireAuthorization("DoctorOnly");
        group.MapPost("/{id:guid}/attachments", UploadAttachment)
            .RequireAuthorization("DoctorOnly")
            .RequireRateLimiting("uploads")
            .WithMetadata(new RequestSizeLimitAttribute(11 * 1024 * 1024))
            .DisableAntiforgery();
        group.MapDelete("/{id:guid}/attachments/{attachmentId:guid}", DeleteAttachment)
            .RequireAuthorization("DoctorOnly");

        return app;
    }

    private static async Task<IResult> GetMyRecords(
        int? limit,
        ClaimsPrincipal principal,
        AppDbContext db,
        CancellationToken ct)
    {
        if (!TryGetUserId(principal, out var userId)) return Results.Unauthorized();
        var take = Math.Clamp(limit ?? 150, 1, 300);

        var records = await db.MedicalRecords.AsNoTracking()
            .AsSplitQuery()
            .Include(r => r.Appointment)
            .Include(r => r.Patient)
            .Include(r => r.Doctor).ThenInclude(d => d.Specialty)
            .Include(r => r.Prescriptions)
            .Include(r => r.Attachments)
            .Where(r => r.PatientId == userId)
            .OrderByDescending(r => r.CreatedAtUtc)
            .Take(take)
            .ToListAsync(ct);

        return Results.Ok(records.Select(ToDto).ToList());
    }

    private static async Task<IResult> GetDoctorRecords(
        Guid? doctorId,
        int? limit,
        ClaimsPrincipal principal,
        AppDbContext db,
        CancellationToken ct)
    {
        if (!TryGetUserId(principal, out var userId)) return Results.Unauthorized();
        var take = Math.Clamp(limit ?? 150, 1, 300);

        var query = db.MedicalRecords.AsNoTracking()
            .AsSplitQuery()
            .Include(r => r.Appointment)
            .Include(r => r.Patient)
            .Include(r => r.Doctor).ThenInclude(d => d.Specialty)
            .Include(r => r.Doctor).ThenInclude(d => d.User)
            .Include(r => r.Prescriptions)
            .Include(r => r.Attachments)
            .AsQueryable();

        if (doctorId.HasValue)
        {
            var doctor = await db.Doctors.AsNoTracking()
                .Include(d => d.User)
                .FirstOrDefaultAsync(d => d.Id == doctorId.Value, ct);
            if (doctor is null) return Results.NotFound();

            if (!DoctorPortalAccess.CanManageDoctor(principal, userId, doctor.UserId, doctor.User.Email))
            {
                return Results.Forbid();
            }

            query = query.Where(r => r.DoctorId == doctorId.Value);
        }
        else
        {
            query = query.Where(r => r.Doctor.UserId == userId);
        }

        var records = await query
            .OrderByDescending(r => r.UpdatedAtUtc ?? r.CreatedAtUtc)
            .Take(take)
            .ToListAsync(ct);

        return Results.Ok(records.Select(ToDto).ToList());
    }

    private static async Task<IResult> GetRecordByAppointment(
        Guid appointmentId,
        ClaimsPrincipal principal,
        AppDbContext db,
        CancellationToken ct)
    {
        if (!TryGetUserId(principal, out var userId)) return Results.Unauthorized();

        var appointment = await db.Appointments.AsNoTracking()
            .Include(a => a.Doctor).ThenInclude(d => d.User)
            .FirstOrDefaultAsync(a => a.Id == appointmentId, ct);

        if (appointment is null) return Results.NotFound();

        if (!DoctorPortalAccess.CanManageDoctor(principal, userId, appointment.Doctor.UserId, appointment.Doctor.User.Email))
        {
            return Results.Forbid();
        }

        if (appointment.Status is AppointmentStatus.Cancelled or AppointmentStatus.NoShow)
        {
            return Results.Conflict(new { detail = "Cannot create or edit a medical record for a cancelled or no-show appointment." });
        }

        var record = await db.MedicalRecords.AsNoTracking()
            .AsSplitQuery()
            .Include(r => r.Appointment)
            .Include(r => r.Patient)
            .Include(r => r.Doctor).ThenInclude(d => d.Specialty)
            .Include(r => r.Prescriptions)
            .Include(r => r.Attachments)
            .FirstOrDefaultAsync(r => r.AppointmentId == appointmentId, ct);

        return record is null ? Results.NoContent() : Results.Ok(ToDto(record));
    }

    private static async Task<IResult> GetRecordById(
        Guid id,
        ClaimsPrincipal principal,
        AppDbContext db,
        ILoggerFactory loggerFactory,
        CancellationToken ct)
    {
        if (!TryGetUserId(principal, out var userId)) return Results.Unauthorized();

        var record = await db.MedicalRecords.AsNoTracking()
            .AsSplitQuery()
            .Include(r => r.Appointment)
            .Include(r => r.Patient)
            .Include(r => r.Doctor).ThenInclude(d => d.Specialty)
            .Include(r => r.Doctor).ThenInclude(d => d.User)
            .Include(r => r.Prescriptions)
            .Include(r => r.Attachments)
            .FirstOrDefaultAsync(r => r.Id == id, ct);

        if (record is null) return Results.NotFound();

        // Strict IDOR protection: only the owning patient or authorized clinic doctor (never Admin) can view
        var isOwner = record.PatientId == userId;
        var isDoctor = !principal.IsInRole(ClinicRoles.Admin) &&
            DoctorPortalAccess.CanManageDoctor(principal, userId, record.Doctor.UserId, record.Doctor.User.Email);

        var logger = loggerFactory.CreateLogger("ClinicFlow.Security.Audit");
        if (!isOwner && !isDoctor)
        {
            logger.LogWarning("IDOR attempt blocked: User {UserId} tried to access MedicalRecord {RecordId}", userId, id);
            return Results.Forbid();
        }

        logger.LogInformation("MedicalRecord {RecordId} accessed by User {UserId} ({Role})", id, userId, principal.FindFirstValue(ClaimTypes.Role));
        return Results.Ok(ToDto(record));
    }

    private static async Task<IResult> DownloadAttachment(
        Guid id,
        Guid attachmentId,
        ClaimsPrincipal principal,
        AppDbContext db,
        IFileStorageService storage,
        ILoggerFactory loggerFactory,
        CancellationToken ct)
    {
        if (!TryGetUserId(principal, out var userId)) return Results.Unauthorized();

        var record = await db.MedicalRecords.AsNoTracking()
            .Include(r => r.Doctor).ThenInclude(d => d.User)
            .Include(r => r.Attachments)
            .FirstOrDefaultAsync(r => r.Id == id, ct);

        if (record is null) return Results.NotFound();

        var isOwner = record.PatientId == userId;
        var isDoctor = !principal.IsInRole(ClinicRoles.Admin) &&
            DoctorPortalAccess.CanManageDoctor(principal, userId, record.Doctor.UserId, record.Doctor.User.Email);

        var logger = loggerFactory.CreateLogger("ClinicFlow.Security.Audit");
        if (!isOwner && !isDoctor)
        {
            logger.LogWarning("IDOR attempt blocked: User {UserId} tried to download attachment {AttachmentId} on MedicalRecord {RecordId}", userId, attachmentId, id);
            return Results.Forbid();
        }

        var attachment = record.Attachments.FirstOrDefault(a => a.Id == attachmentId);
        if (attachment is null) return Results.NotFound();

        var signedRemote = storage.ResolvePrivateRemoteUrl(attachment.Url);
        if (signedRemote is not null)
        {
            return Results.Redirect(signedRemote);
        }

        if (string.Equals(attachment.StorageProvider, "Cloudinary", StringComparison.OrdinalIgnoreCase) &&
            Uri.TryCreate(attachment.Url, UriKind.Absolute, out var remoteUri) &&
            (remoteUri.Scheme == Uri.UriSchemeHttps || remoteUri.Scheme == Uri.UriSchemeHttp))
        {
            return Results.Redirect(remoteUri.ToString());
        }

        var path = storage.ResolvePrivateFilePath(attachment.Url);
        if (path is null) return Results.NotFound();

        return Results.File(path, attachment.ContentType, enableRangeProcessing: true);
    }

    private static async Task<IResult> UpsertRecord(
        UpsertMedicalRecordRequest request,
        ClaimsPrincipal principal,
        AppDbContext db,
        IClinicRealtimeNotifier realtime,
        CancellationToken ct)
    {
        if (!TryGetUserId(principal, out var userId)) return Results.Unauthorized();

        var appointment = await db.Appointments
            .Include(a => a.Doctor).ThenInclude(d => d.Specialty)
            .Include(a => a.Doctor).ThenInclude(d => d.User)
            .Include(a => a.Patient)
            .FirstOrDefaultAsync(a => a.Id == request.AppointmentId, ct);

        if (appointment is null)
        {
            return Results.NotFound(new { detail = "Appointment not found." });
        }

        if (!DoctorPortalAccess.CanManageDoctor(principal, userId, appointment.Doctor.UserId, appointment.Doctor.User.Email))
        {
            return Results.Forbid();
        }

        if (appointment.Status is AppointmentStatus.Cancelled or AppointmentStatus.NoShow)
        {
            return Results.Conflict(new { detail = "Cannot create or edit a medical record for a cancelled or no-show appointment." });
        }

        var existing = await db.MedicalRecords
            .Include(r => r.Prescriptions)
            .Include(r => r.Attachments)
            .FirstOrDefaultAsync(r => r.AppointmentId == appointment.Id, ct);

        var isNew = existing is null;
        if (existing is null)
        {
            existing = MedicalRecord.Create(
                appointment.Id,
                appointment.PatientId,
                appointment.DoctorId,
                request.Diagnosis,
                request.ClinicalNotes,
                request.BloodPressure,
                request.HeartRateBpm,
                request.TemperatureC);
            db.MedicalRecords.Add(existing);

            // Transactional Outbox event for patient notification
            db.OutboxMessages.Add(OutboxMessage.Create(
                "MedicalRecordCreated",
                new
                {
                    UserId = appointment.PatientId,
                    Title = "New Medical Record & Prescription",
                    TitleAr = "سجل طبي ووصفة جديدة",
                    Body = $"{appointment.Doctor.FullName} added your consultation summary for {appointment.Code}.",
                    BodyAr = $"أضاف {appointment.Doctor.FullNameAr} ملخص الكشف للموعد {appointment.Code}."
                }));
        }
        else
        {
            existing.UpdateDetails(request.Diagnosis, request.ClinicalNotes, request.BloodPressure, request.HeartRateBpm, request.TemperatureC);
            db.Prescriptions.RemoveRange(existing.Prescriptions);
            existing.Prescriptions.Clear();

            db.OutboxMessages.Add(OutboxMessage.Create(
                "MedicalRecordUpdated",
                new
                {
                    UserId = appointment.PatientId,
                    Title = "Medical Record Updated",
                    TitleAr = "تم تحديث السجل الطبي",
                    Body = $"{appointment.Doctor.FullName} updated your consultation summary for {appointment.Code}.",
                    BodyAr = $"قام {appointment.Doctor.FullNameAr} بتحديث ملخص الكشف للموعد {appointment.Code}."
                }));
        }

        if (request.Prescriptions is not null)
        {
            foreach (var p in request.Prescriptions)
            {
                var rx = Prescription.Create(existing.Id, p.MedicationName, p.Dosage, p.Frequency, p.DurationDays);
                db.Prescriptions.Add(rx);
                if (!existing.Prescriptions.Contains(rx))
                {
                    existing.Prescriptions.Add(rx);
                }
            }
        }

        var prevStatus = appointment.Status;
        // Auto-complete appointment if currently CheckedIn or Confirmed
        if (appointment.Status == AppointmentStatus.Confirmed)
        {
            appointment.TransitionTo(AppointmentStatus.CheckedIn);
        }
        if (appointment.Status == AppointmentStatus.CheckedIn)
        {
            appointment.TransitionTo(AppointmentStatus.Completed);
        }

        await db.SaveChangesAsync(ct);
        await realtime.NotifyMedicalRecordChangedAsync(appointment.PatientId, appointment.DoctorId, existing.Id, isNew ? "created" : "updated", ct);
        if (appointment.Status != prevStatus)
        {
            await realtime.NotifyAppointmentChangedAsync(appointment.PatientId, appointment.DoctorId, appointment.Id, appointment.Code, appointment.Status, ct);
        }

        return Results.Ok(new MedicalRecordDto(
            existing.Id,
            existing.AppointmentId,
            appointment.Code,
            existing.PatientId,
            appointment.Patient.FullName,
            existing.DoctorId,
            appointment.Doctor.FullName,
            appointment.Doctor.Specialty.Name,
            existing.Diagnosis,
            existing.ClinicalNotes,
            existing.BloodPressure,
            existing.HeartRateBpm,
            existing.TemperatureC,
            existing.CreatedAtUtc,
            existing.Prescriptions.Select(p => new PrescriptionDto(p.Id, p.MedicationName, p.Dosage, p.Frequency, p.DurationDays)).ToList(),
            existing.Attachments.Select(a => new MedicalAttachmentDto(
                a.Id, a.FileName, a.ContentType, a.SizeBytes, ResolveAttachmentClientUrl(existing.Id, a), a.StorageProvider, a.UploadedAtUtc)).ToList(),
            existing.UpdatedAtUtc));
    }

    private static async Task<IResult> UploadAttachment(
        Guid id,
        IFormFile file,
        ClaimsPrincipal principal,
        AppDbContext db,
        IFileStorageService storage,
        IClinicRealtimeNotifier realtime,
        CancellationToken ct)
    {
        if (!TryGetUserId(principal, out var userId)) return Results.Unauthorized();

        var record = await db.MedicalRecords
            .Include(r => r.Doctor).ThenInclude(d => d.User)
            .FirstOrDefaultAsync(r => r.Id == id, ct);

        if (record is null) return Results.NotFound();
        if (!DoctorPortalAccess.CanManageDoctor(principal, userId, record.Doctor.UserId, record.Doctor.User.Email))
        {
            return Results.Forbid();
        }

        var (validated, error) = await FileUploadValidator.ValidateMedicalAttachmentAsync(file, 10 * 1024 * 1024, ct);
        if (validated is null)
        {
            return Results.BadRequest(new { detail = error });
        }

        var uploaded = await storage.UploadAsync(file, "medical-reports", validated.CanonicalExtension, isPrivate: true, ct: ct);
        var attachment = MedicalAttachment.Create(
            record.Id,
            validated.SafeDisplayName,
            validated.ContentType,
            file.Length,
            uploaded.Url,
            uploaded.Provider);
        db.MedicalAttachments.Add(attachment);
        record.TouchUpdated();

        db.OutboxMessages.Add(OutboxMessage.Create(
            "AttachmentUploaded",
            new
            {
                UserId = record.PatientId,
                Title = "New Lab Report Available",
                TitleAr = "تقرير فحص جديد متاح",
                Body = $"A new medical attachment ({validated.SafeDisplayName}) was added to your vault.",
                BodyAr = $"تمت إضافة مرفق طبي جديد ({validated.SafeDisplayName}) إلى سجلك الطبي."
            }));

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch
        {
            await storage.DeleteAsync(uploaded.Url, uploaded.Provider, CancellationToken.None);
            throw;
        }

        var publicUrl = ResolveAttachmentClientUrl(record.Id, attachment);
        await realtime.NotifyMedicalRecordChangedAsync(record.PatientId, record.DoctorId, record.Id, "attachment-added", ct);
        return Results.Created($"/api/records/{record.Id}", new MedicalAttachmentDto(
            attachment.Id, attachment.FileName, attachment.ContentType,
            attachment.SizeBytes, publicUrl, attachment.StorageProvider, attachment.UploadedAtUtc));
    }

    private static async Task<IResult> DeleteAttachment(
        Guid id,
        Guid attachmentId,
        ClaimsPrincipal principal,
        AppDbContext db,
        IFileStorageService storage,
        IClinicRealtimeNotifier realtime,
        CancellationToken ct)
    {
        if (!TryGetUserId(principal, out var userId)) return Results.Unauthorized();

        var record = await db.MedicalRecords
            .Include(r => r.Doctor).ThenInclude(d => d.User)
            .Include(r => r.Attachments)
            .FirstOrDefaultAsync(r => r.Id == id, ct);

        if (record is null) return Results.NotFound();
        if (!DoctorPortalAccess.CanManageDoctor(principal, userId, record.Doctor.UserId, record.Doctor.User.Email))
        {
            return Results.Forbid();
        }

        var attachment = record.Attachments.FirstOrDefault(a => a.Id == attachmentId);
        if (attachment is null) return Results.NotFound();

        var urlToDelete = attachment.Url;
        var providerToDelete = attachment.StorageProvider;
        db.MedicalAttachments.Remove(attachment);
        record.TouchUpdated();
        await db.SaveChangesAsync(ct);
        await storage.DeleteAsync(urlToDelete, providerToDelete, ct);
        await realtime.NotifyMedicalRecordChangedAsync(record.PatientId, record.DoctorId, record.Id, "attachment-deleted", ct);

        return Results.Ok(new { id = attachmentId, recordId = record.Id });
    }

    private static string ResolveAttachmentClientUrl(Guid recordId, MedicalAttachment a) =>
        $"/api/records/{recordId}/attachments/{a.Id}/download";

    private static MedicalRecordDto ToDto(MedicalRecord r) => new(
        r.Id,
        r.AppointmentId,
        r.Appointment.Code,
        r.PatientId,
        r.Patient.FullName,
        r.DoctorId,
        r.Doctor.FullName,
        r.Doctor.Specialty.Name,
        r.Diagnosis,
        r.ClinicalNotes,
        r.BloodPressure,
        r.HeartRateBpm,
        r.TemperatureC,
        r.CreatedAtUtc,
        r.Prescriptions.Select(p => new PrescriptionDto(p.Id, p.MedicationName, p.Dosage, p.Frequency, p.DurationDays)).ToList(),
        r.Attachments.Select(a => new MedicalAttachmentDto(
            a.Id, a.FileName, a.ContentType, a.SizeBytes, ResolveAttachmentClientUrl(r.Id, a), a.StorageProvider, a.UploadedAtUtc)).ToList(),
        r.UpdatedAtUtc);

    private static bool TryGetUserId(ClaimsPrincipal principal, out Guid userId) =>
        Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out userId);
}
