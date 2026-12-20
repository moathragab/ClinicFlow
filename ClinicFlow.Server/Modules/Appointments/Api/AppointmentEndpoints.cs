using System.Security.Claims;
using ClinicFlow.Server.Common.Caching;
using ClinicFlow.Server.Common.Data;
using ClinicFlow.Server.Common.Security;
using ClinicFlow.Server.Common.Validation;
using ClinicFlow.Server.Modules.Appointments.Contracts;
using ClinicFlow.Server.Modules.Appointments.Domain;
using ClinicFlow.Server.Modules.Appointments.Services;
using ClinicFlow.Server.Modules.Directory.Api;
using ClinicFlow.Server.Modules.Identity.Domain;
using ClinicFlow.Server.Modules.Notifications.Domain;
using ClinicFlow.Server.Modules.Realtime;
using Dapper;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace ClinicFlow.Server.Modules.Appointments.Api;

public static class AppointmentEndpoints
{
    public static IEndpointRouteBuilder MapAppointmentEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/appointments").WithTags("Appointments");

        group.MapGet("/slots", GetSlots);
        group.MapGet("/my", GetMyAppointments).RequireAuthorization("PatientOnly");
        group.MapGet("/doctor-queue", GetDoctorQueue).RequireAuthorization("DoctorOnly");
        group.MapGet("/admin", GetAllAppointments).RequireAuthorization("AdminOnly");
        group.MapPost("/", BookAppointment)
            .AddEndpointFilter<ValidationFilter<BookAppointmentRequest>>()
            .RequireAuthorization("PatientOnly")
            .RequireRateLimiting("booking");
        group.MapPatch("/{id:guid}/status", UpdateStatus)
            .AddEndpointFilter<ValidationFilter<UpdateAppointmentStatusRequest>>()
            .RequireAuthorization();
        group.MapPost("/check-in/{code}", CheckInByCode).RequireAuthorization("AdminOnly");

        return app;
    }

    private static async Task<IResult> GetSlots(
        Guid doctorId,
        DateOnly? date,
        SlotEngine slotEngine,
        CancellationToken ct)
    {
        var targetDate = date ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var slots = await slotEngine.GetSlotsAsync(doctorId, targetDate, ct);
        return Results.Ok(slots);
    }

    private static async Task<IResult> GetMyAppointments(
        int? limit,
        ClaimsPrincipal principal,
        IDbConnectionFactory dbFactory,
        CancellationToken ct)
    {
        if (!TryGetUserId(principal, out var userId)) return Results.Unauthorized();
        var take = Math.Clamp(limit ?? 150, 1, 300);

        using var conn = await dbFactory.OpenConnectionAsync(ct);
        const string sql = """
            SELECT a."Id", a."Code", a."PatientId", u."FullName" AS "PatientName", u."Email" AS "PatientEmail",
                   a."DoctorId", d."FullName" AS "DoctorName", d."FullNameAr" AS "DoctorNameAr",
                   s."Name" AS "SpecialtyName", d."RoomNumber", d."ConsultationFee",
                   a."StartAtUtc", a."EndAtUtc", a."Status", a."Reason", a."CheckInToken", a."CreatedAtUtc"
            FROM "Appointments" a
            INNER JOIN "Users" u ON u."Id" = a."PatientId"
            INNER JOIN "Doctors" d ON d."Id" = a."DoctorId"
            INNER JOIN "Specialties" s ON s."Id" = d."SpecialtyId"
            WHERE a."PatientId" = @PatientId
            ORDER BY a."StartAtUtc" DESC
            LIMIT @Take;
            """;

        var items = (await conn.QueryAsync<AppointmentDto>(sql, new { PatientId = userId, Take = take })).ToList();
        return Results.Ok(items);
    }

    private static async Task<IResult> GetDoctorQueue(
        Guid? doctorId,
        int? limit,
        ClaimsPrincipal principal,
        IDbConnectionFactory dbFactory,
        CancellationToken ct)
    {
        if (!TryGetUserId(principal, out var userId)) return Results.Unauthorized();
        var take = Math.Clamp(limit ?? 150, 1, 300);

        using var conn = await dbFactory.OpenConnectionAsync(ct);

        if (doctorId.HasValue)
        {
            const string targetSql = """
                SELECT d."UserId", u."Email"
                FROM "Doctors" d
                INNER JOIN "Users" u ON u."Id" = d."UserId"
                WHERE d."Id" = @DoctorId;
                """;
            var target = await conn.QueryFirstOrDefaultAsync<DoctorAccessTarget>(targetSql, new { DoctorId = doctorId.Value });
            if (target is null) return Results.NotFound();

            if (!DoctorPortalAccess.CanManageDoctor(principal, userId, target.UserId, target.Email))
            {
                return Results.Forbid();
            }

            const string doctorQueueSql = """
                SELECT a."Id", a."Code", a."PatientId", u."FullName" AS "PatientName", u."Email" AS "PatientEmail",
                       a."DoctorId", d."FullName" AS "DoctorName", d."FullNameAr" AS "DoctorNameAr",
                       s."Name" AS "SpecialtyName", d."RoomNumber", d."ConsultationFee",
                       a."StartAtUtc", a."EndAtUtc", a."Status", a."Reason", a."CheckInToken", a."CreatedAtUtc"
                FROM "Appointments" a
                INNER JOIN "Users" u ON u."Id" = a."PatientId"
                INNER JOIN "Doctors" d ON d."Id" = a."DoctorId"
                INNER JOIN "Specialties" s ON s."Id" = d."SpecialtyId"
                WHERE a."DoctorId" = @DoctorId
                ORDER BY a."StartAtUtc" ASC
                LIMIT @Take;
                """;
            var scopedItems = (await conn.QueryAsync<AppointmentDto>(doctorQueueSql, new { DoctorId = doctorId.Value, Take = take })).ToList();
            return Results.Ok(scopedItems);
        }

        const string sql = """
            SELECT a."Id", a."Code", a."PatientId", u."FullName" AS "PatientName", u."Email" AS "PatientEmail",
                   a."DoctorId", d."FullName" AS "DoctorName", d."FullNameAr" AS "DoctorNameAr",
                   s."Name" AS "SpecialtyName", d."RoomNumber", d."ConsultationFee",
                   a."StartAtUtc", a."EndAtUtc", a."Status", a."Reason", a."CheckInToken", a."CreatedAtUtc"
            FROM "Appointments" a
            INNER JOIN "Users" u ON u."Id" = a."PatientId"
            INNER JOIN "Doctors" d ON d."Id" = a."DoctorId"
            INNER JOIN "Specialties" s ON s."Id" = d."SpecialtyId"
            WHERE d."UserId" = @UserId
            ORDER BY a."StartAtUtc" ASC
            LIMIT @Take;
            """;

        var items = (await conn.QueryAsync<AppointmentDto>(sql, new { UserId = userId, Take = take })).ToList();
        return Results.Ok(items);
    }

    private static async Task<IResult> GetAllAppointments(
        string? search,
        string? status,
        IDbConnectionFactory dbFactory,
        CancellationToken ct)
    {
        using var conn = await dbFactory.OpenConnectionAsync(ct);
        const string sql = """
            SELECT a."Id", a."Code", a."PatientId", u."FullName" AS "PatientName", u."Email" AS "PatientEmail",
                   a."DoctorId", d."FullName" AS "DoctorName", d."FullNameAr" AS "DoctorNameAr",
                   s."Name" AS "SpecialtyName", d."RoomNumber", d."ConsultationFee",
                   a."StartAtUtc", a."EndAtUtc", a."Status", a."Reason", a."CheckInToken", a."CreatedAtUtc"
            FROM "Appointments" a
            INNER JOIN "Users" u ON u."Id" = a."PatientId"
            INNER JOIN "Doctors" d ON d."Id" = a."DoctorId"
            INNER JOIN "Specialties" s ON s."Id" = d."SpecialtyId"
            WHERE (@Status IS NULL OR a."Status" = @Status)
              AND (@Search IS NULL OR a."Code" ILIKE '%' || @Search || '%' OR u."FullName" ILIKE '%' || @Search || '%' OR d."FullName" ILIKE '%' || @Search || '%')
            ORDER BY a."StartAtUtc" DESC
            LIMIT 100;
            """;

        var items = (await conn.QueryAsync<AppointmentDto>(sql, new
        {
            Status = string.IsNullOrWhiteSpace(status) ? null : status.Trim(),
            Search = string.IsNullOrWhiteSpace(search) ? null : search.Trim()
        })).ToList();

        return Results.Ok(items);
    }

    private static async Task<IResult> BookAppointment(
        BookAppointmentRequest request,
        ClaimsPrincipal principal,
        AppDbContext db,
        RedisCacheHelper cache,
        IClinicRealtimeNotifier realtime,
        CancellationToken ct)
    {
        if (!TryGetUserId(principal, out var patientId)) return Results.Unauthorized();

        var doctor = await db.Doctors.AsNoTracking()
            .Include(d => d.Specialty)
            .Include(d => d.Schedules)
            .FirstOrDefaultAsync(d => d.Id == request.DoctorId && d.IsActive, ct);

        if (doctor is null)
        {
            return Results.NotFound(new { detail = "Doctor not found or inactive." });
        }

        var nowUtc = DateTimeOffset.UtcNow;
        var startUtc = request.StartAtUtc.ToUniversalTime();
        if (startUtc <= nowUtc.AddMinutes(-5))
        {
            return Results.BadRequest(new { detail = "Cannot book a slot in the past." });
        }
        if (startUtc > nowUtc.AddDays(90))
        {
            return Results.BadRequest(new { detail = "Appointments can only be booked up to 90 days in advance." });
        }
        if (startUtc.Second != 0 || startUtc.Millisecond != 0)
        {
            return Results.BadRequest(new { detail = "Slot start time must align to an exact minute." });
        }

        var schedule = doctor.Schedules.FirstOrDefault(s => s.DayOfWeek == startUtc.DayOfWeek);
        if (schedule is null || !schedule.IsWorkingDay || schedule.SlotMinutes is < 10 or > 120)
        {
            return Results.BadRequest(new { detail = "Doctor is not available on the selected day." });
        }

        var duration = schedule.SlotMinutes;
        var slotStartTime = TimeOnly.FromDateTime(startUtc.UtcDateTime);
        var slotEndTime = slotStartTime.AddMinutes(duration, out var wrappedDays);
        var offsetMinutes = (int)(slotStartTime - schedule.StartTime).TotalMinutes;
        if (wrappedDays > 0 || slotStartTime < schedule.StartTime || slotEndTime > schedule.EndTime || offsetMinutes < 0 || offsetMinutes % duration != 0)
        {
            return Results.BadRequest(new { detail = "Selected time does not match the doctor's available slot schedule." });
        }

        var endUtc = startUtc.AddMinutes(duration);
        var hasDoctorOverlap = await db.Appointments.AsNoTracking().AnyAsync(a =>
            a.DoctorId == doctor.Id &&
            a.Status != AppointmentStatus.Cancelled &&
            a.StartAtUtc < endUtc &&
            a.EndAtUtc > startUtc, ct);
        if (hasDoctorOverlap)
        {
            return Results.Conflict(new { detail = "This time slot was just reserved by another patient. Please pick another slot." });
        }

        var hasPatientOverlap = await db.Appointments.AsNoTracking().AnyAsync(a =>
            a.PatientId == patientId &&
            a.Status != AppointmentStatus.Cancelled &&
            a.StartAtUtc < endUtc &&
            a.EndAtUtc > startUtc, ct);
        if (hasPatientOverlap)
        {
            return Results.Conflict(new { detail = "You already have another appointment booked at this time." });
        }

        var appointment = Appointment.Create(patientId, doctor.Id, startUtc, duration, request.Reason);
        db.Appointments.Add(appointment);
        db.OutboxMessages.Add(OutboxMessage.Create(
            "AppointmentBooked",
            new
            {
                UserId = patientId,
                Title = $"Appointment Confirmed ({appointment.Code})",
                TitleAr = $"تم تأكيد الموعد ({appointment.Code})",
                Body = $"Your visit with {doctor.FullName} is set for {appointment.StartAtUtc:MMM dd, HH:mm} UTC.",
                BodyAr = $"موعدك مع {doctor.FullNameAr} محجوز في {appointment.StartAtUtc:yyyy-MM-dd HH:mm}."
            }));

        try
        {
            await db.SaveChangesAsync(ct);
            await cache.RemoveAsync(DirectoryEndpoints.PulseCacheKey, ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException pg && pg.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            if (string.Equals(pg.ConstraintName, "IX_Appointments_DoctorId_StartAtUtc", StringComparison.OrdinalIgnoreCase))
            {
                return Results.Conflict(new { detail = "This time slot was just reserved by another patient. Please pick another slot." });
            }
            return Results.Conflict(new { detail = "Could not finalize booking due to a concurrent conflict. Please try again." });
        }

        var patient = await db.Users.AsNoTracking().FirstAsync(u => u.Id == patientId, ct);
        await realtime.NotifyAppointmentChangedAsync(patientId, doctor.Id, appointment.Id, appointment.Code, appointment.Status, ct);

        return Results.Created($"/api/appointments/{appointment.Id}", new AppointmentDto(
            appointment.Id, appointment.Code, patient.Id, patient.FullName, patient.Email,
            doctor.Id, doctor.FullName, doctor.FullNameAr, doctor.Specialty.Name,
            doctor.RoomNumber, doctor.ConsultationFee,
            appointment.StartAtUtc, appointment.EndAtUtc, appointment.Status,
            appointment.Reason, appointment.CheckInToken, appointment.CreatedAtUtc));
    }

    private static async Task<IResult> UpdateStatus(
        Guid id,
        UpdateAppointmentStatusRequest request,
        ClaimsPrincipal principal,
        AppDbContext db,
        RedisCacheHelper cache,
        IClinicRealtimeNotifier realtime,
        CancellationToken ct)
    {
        if (!TryGetUserId(principal, out var userId)) return Results.Unauthorized();

        var appointment = await db.Appointments
            .Include(a => a.Doctor).ThenInclude(d => d.User)
            .FirstOrDefaultAsync(a => a.Id == id, ct);

        if (appointment is null) return Results.NotFound();

        var isAdmin = principal.IsInRole(ClinicRoles.Admin);
        var canDoctorManage = DoctorPortalAccess.CanManageDoctor(principal, userId, appointment.Doctor.UserId, appointment.Doctor.User.Email);
        var isOwnerPatient = appointment.PatientId == userId;

        if (!isAdmin && !canDoctorManage)
        {
            if (!(isOwnerPatient && request.Status == AppointmentStatus.Cancelled))
            {
                return Results.Forbid();
            }
            if (appointment.StartAtUtc <= DateTimeOffset.UtcNow)
            {
                return Results.Conflict(new { detail = "Cannot cancel an appointment that has already started." });
            }
        }

        appointment.TransitionTo(request.Status);
        if (request.Status is AppointmentStatus.Cancelled or AppointmentStatus.CheckedIn)
        {
            db.OutboxMessages.Add(OutboxMessage.Create(
                $"Appointment{request.Status}",
                new
                {
                    UserId = appointment.PatientId,
                    Title = $"Appointment {request.Status} ({appointment.Code})",
                    TitleAr = request.Status == AppointmentStatus.Cancelled
                        ? $"تم إلغاء الموعد ({appointment.Code})"
                        : $"تم تسجيل حضورك ({appointment.Code})",
                    Body = $"Your appointment {appointment.Code} status is now {request.Status}.",
                    BodyAr = $"حالة موعدك {appointment.Code} أصبحت الآن {request.Status}."
                }));
        }
        await db.SaveChangesAsync(ct);
        await cache.RemoveAsync(DirectoryEndpoints.PulseCacheKey, ct);
        await realtime.NotifyAppointmentChangedAsync(appointment.PatientId, appointment.DoctorId, appointment.Id, appointment.Code, appointment.Status, ct);
        return Results.Ok(new { appointment.Id, appointment.Code, appointment.Status });
    }

    private static async Task<IResult> CheckInByCode(
        string code,
        AppDbContext db,
        RedisCacheHelper cache,
        IClinicRealtimeNotifier realtime,
        CancellationToken ct)
    {
        var raw = Uri.UnescapeDataString(code).Trim();
        if (string.IsNullOrWhiteSpace(raw))
        {
            return Results.BadRequest(new { detail = "Appointment code is required." });
        }

        Appointment? appointment;
        if (raw.StartsWith("CF:", StringComparison.OrdinalIgnoreCase))
        {
            var normalizedToken = "CF:" + raw[3..].ToLowerInvariant();
            appointment = await db.Appointments.FirstOrDefaultAsync(a => a.CheckInToken == normalizedToken, ct);
        }
        else
        {
            var normalized = (raw.StartsWith('#') ? raw : $"#{raw}").ToUpperInvariant();
            appointment = await db.Appointments.FirstOrDefaultAsync(a => a.Code == normalized, ct);
        }

        if (appointment is null) return Results.NotFound(new { detail = $"Appointment {raw} not found." });

        if (appointment.Status != AppointmentStatus.CheckedIn)
        {
            appointment.TransitionTo(AppointmentStatus.CheckedIn);
            db.OutboxMessages.Add(OutboxMessage.Create(
                "AppointmentCheckedIn",
                new
                {
                    UserId = appointment.PatientId,
                    Title = $"Checked In ({appointment.Code})",
                    TitleAr = $"تم تسجيل حضورك ({appointment.Code})",
                    Body = $"You are checked in for appointment {appointment.Code}.",
                    BodyAr = $"تم تسجيل حضورك للموعد {appointment.Code}."
                }));
            await db.SaveChangesAsync(ct);
            await cache.RemoveAsync(DirectoryEndpoints.PulseCacheKey, ct);
            await realtime.NotifyAppointmentChangedAsync(appointment.PatientId, appointment.DoctorId, appointment.Id, appointment.Code, appointment.Status, ct);
        }

        return Results.Ok(new { appointment.Id, appointment.Code, appointment.Status });
    }

    private static bool TryGetUserId(ClaimsPrincipal principal, out Guid userId) =>
        Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out userId);

    private sealed record DoctorAccessTarget(Guid UserId, string Email);
}
