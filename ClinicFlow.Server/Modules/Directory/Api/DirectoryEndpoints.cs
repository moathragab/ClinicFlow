using System.Security.Claims;
using ClinicFlow.Server.Common.Caching;
using ClinicFlow.Server.Common.Data;
using ClinicFlow.Server.Common.Security;
using ClinicFlow.Server.Common.Validation;
using ClinicFlow.Server.Modules.Appointments.Domain;
using ClinicFlow.Server.Modules.Directory.Contracts;
using ClinicFlow.Server.Modules.Directory.Domain;
using ClinicFlow.Server.Modules.Identity.Domain;
using ClinicFlow.Server.Modules.MedicalRecords.Services;
using ClinicFlow.Server.Modules.Realtime;
using Dapper;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace ClinicFlow.Server.Modules.Directory.Api;

public static class DirectoryEndpoints
{
    private const string SpecialtiesCacheKey = "clinicflow:specialties:v3";
    private const string DoctorsCacheKey = "clinicflow:doctors:active:v3";
    public const string PulseCacheKey = "clinicflow:pulse:v2";

    public static IEndpointRouteBuilder MapDirectoryEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/directory").WithTags("Directory");

        group.MapGet("/specialties", GetSpecialties);
        group.MapGet("/doctors", GetDoctors);
        group.MapGet("/pulse", GetClinicPulse);
        group.MapGet("/doctor-portal", GetDoctorPortalDoctors).RequireAuthorization("DoctorOnly");
        group.MapGet("/doctors/{id:guid}", GetDoctorById);
        group.MapGet("/doctors/{id:guid}/schedule", GetDoctorSchedule);

        group.MapPost("/specialties", CreateSpecialty).AddEndpointFilter<ValidationFilter<CreateSpecialtyRequest>>().RequireAuthorization("AdminOnly");
        group.MapPost("/doctors", CreateDoctor).AddEndpointFilter<ValidationFilter<CreateDoctorRequest>>().RequireAuthorization("AdminOnly");
        group.MapPost("/doctors/{id:guid}/avatar", UploadDoctorAvatar)
            .RequireAuthorization("AdminOnly")
            .RequireRateLimiting("uploads")
            .WithMetadata(new RequestSizeLimitAttribute(6 * 1024 * 1024))
            .DisableAntiforgery();
        group.MapDelete("/doctors/{id:guid}/avatar", DeleteDoctorAvatar).RequireAuthorization("AdminOnly");
        group.MapPatch("/doctors/{id:guid}/active", ToggleDoctorActive).RequireAuthorization("AdminOnly");
        group.MapPut("/doctors/{id:guid}/schedule", UpdateSchedule)
            .AddEndpointFilter<ValidationFilter<UpdateScheduleRequest>>()
            .RequireAuthorization("DoctorOrAdmin");

        return app;
    }

    private static async Task<IResult> GetSpecialties(
        IDbConnectionFactory dbFactory,
        RedisCacheHelper cache,
        CancellationToken ct)
    {
        var cached = await cache.GetAsync<List<SpecialtyDto>>(SpecialtiesCacheKey, ct);
        if (cached is not null) return Results.Ok(cached);

        using var conn = await dbFactory.OpenConnectionAsync(ct);
        const string sql = """
            SELECT s."Id", s."Name", s."NameAr", s."Slug",
                   COUNT(d."Id") FILTER (WHERE d."IsActive" = true)::int AS "ActiveDoctorCount"
            FROM "Specialties" s
            LEFT JOIN "Doctors" d ON d."SpecialtyId" = s."Id"
            GROUP BY s."Id", s."Name", s."NameAr", s."Slug"
            ORDER BY s."Name";
            """;

        var list = (await conn.QueryAsync<SpecialtyDto>(sql)).ToList();
        await cache.SetAsync(SpecialtiesCacheKey, list, TimeSpan.FromMinutes(10), ct);
        return Results.Ok(list);
    }

    private static async Task<IResult> GetDoctors(
        IDbConnectionFactory dbFactory,
        RedisCacheHelper cache,
        ClaimsPrincipal principal,
        Guid? specialtyId = null,
        string? search = null,
        bool includeInactive = false,
        CancellationToken ct = default)
    {
        var allowInactive = includeInactive && principal.IsInRole(ClinicRoles.Admin);
        List<DoctorDto>? doctors = null;

        if (!allowInactive)
        {
            doctors = await cache.GetAsync<List<DoctorDto>>(DoctorsCacheKey, ct);
        }

        if (doctors is null)
        {
            using var conn = await dbFactory.OpenConnectionAsync(ct);
            const string sql = """
                SELECT d."Id", d."UserId", d."SpecialtyId",
                       s."Name" AS "SpecialtyName", s."NameAr" AS "SpecialtyNameAr",
                       d."FullName", d."FullNameAr", d."Bio", d."BioAr", d."RoomNumber",
                       d."ConsultationFee", d."YearsExperience", d."Rating", d."ReviewCount",
                       d."AvatarUrl", d."IsActive"
                FROM "Doctors" d
                INNER JOIN "Specialties" s ON s."Id" = d."SpecialtyId"
                WHERE (@AllowInactive = true OR d."IsActive" = true)
                ORDER BY d."Rating" DESC, d."FullName";
                """;

            doctors = (await conn.QueryAsync<DoctorDto>(sql, new
            {
                AllowInactive = allowInactive
            })).ToList();

            if (!allowInactive)
            {
                await cache.SetAsync(DoctorsCacheKey, doctors, TimeSpan.FromMinutes(5), ct);
            }
        }

        IEnumerable<DoctorDto> filtered = doctors;
        if (specialtyId.HasValue)
        {
            filtered = filtered.Where(d => d.SpecialtyId == specialtyId.Value);
        }
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            filtered = filtered.Where(d =>
                d.FullName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                d.FullNameAr.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                d.SpecialtyName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                d.SpecialtyNameAr.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        return Results.Ok(filtered.ToList());
    }

    private static async Task<IResult> GetClinicPulse(
        AppDbContext db,
        RedisCacheHelper cache,
        CancellationToken ct)
    {
        var cached = await cache.GetAsync<ClinicPulseDto>(PulseCacheKey, ct);
        if (cached is not null) return Results.Ok(cached);

        var activeDoctors = await db.Doctors.AsNoTracking()
            .Where(d => d.IsActive)
            .Select(d => new
            {
                d.Id,
                d.SpecialtyId,
                Schedules = d.Schedules.Select(s => new { s.DayOfWeek, s.IsWorkingDay, s.StartTime, s.EndTime, s.SlotMinutes }).ToList()
            })
            .ToListAsync(ct);

        var activeSpecialties = activeDoctors.Select(d => d.SpecialtyId).Distinct().Count();

        var nowUtc = DateTimeOffset.UtcNow;
        var baseDate = DateOnly.FromDateTime(nowUtc.Hour >= 16 ? nowUtc.UtcDateTime.AddDays(1) : nowUtc.UtcDateTime);
        var targetDate = baseDate;
        var daySlots = new List<(Guid DoctorId, DateTimeOffset StartAtUtc)>();

        for (var offset = 0; offset < 7; offset++)
        {
            var candidate = baseDate.AddDays(offset);
            var candidateSlots = new List<(Guid DoctorId, DateTimeOffset StartAtUtc)>();
            foreach (var doc in activeDoctors)
            {
                var sched = doc.Schedules.FirstOrDefault(s => s.DayOfWeek == candidate.DayOfWeek && s.IsWorkingDay);
                if (sched is null || sched.SlotMinutes is < 10 or > 120) continue;

                var cursor = sched.StartTime;
                while (cursor.AddMinutes(sched.SlotMinutes) <= sched.EndTime)
                {
                    var slotStart = new DateTimeOffset(candidate.ToDateTime(cursor), TimeSpan.Zero);
                    if (slotStart > nowUtc.AddMinutes(-5))
                    {
                        candidateSlots.Add((doc.Id, slotStart));
                    }
                    cursor = cursor.AddMinutes(sched.SlotMinutes);
                }
            }

            if (candidateSlots.Count > 0)
            {
                targetDate = candidate;
                daySlots = candidateSlots;
                break;
            }
        }

        var dayStartUtc = new DateTimeOffset(targetDate.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        var dayEndUtc = dayStartUtc.AddDays(1);

        var bookedStarts = await db.Appointments.AsNoTracking()
            .Where(a =>
                a.Doctor.IsActive &&
                a.StartAtUtc >= dayStartUtc &&
                a.StartAtUtc < dayEndUtc &&
                a.Status != AppointmentStatus.Cancelled)
            .Select(a => new { a.DoctorId, a.StartAtUtc })
            .ToListAsync(ct);

        var bookedSet = bookedStarts
            .Select(x => (x.DoctorId, x.StartAtUtc.ToUniversalTime()))
            .ToHashSet();

        var totalSlots = daySlots.Count;
        var bookedSlots = daySlots.Count(s => bookedSet.Contains((s.DoctorId, s.StartAtUtc.ToUniversalTime())));
        var availableSlots = Math.Max(0, totalSlots - bookedSlots);

        int availabilityPercent;
        if (totalSlots == 0 || availableSlots == 0)
        {
            availabilityPercent = 0;
        }
        else if (bookedSlots == 0)
        {
            availabilityPercent = 100;
        }
        else
        {
            availabilityPercent = Math.Clamp(
                (int)Math.Round(availableSlots * 100.0 / totalSlots, MidpointRounding.AwayFromZero),
                1,
                99);
        }

        var loadLevel = availabilityPercent <= 30 ? "high" : availabilityPercent <= 65 ? "moderate" : "calm";

        var pulse = new ClinicPulseDto(
            activeDoctors.Count,
            activeSpecialties,
            targetDate.ToString("yyyy-MM-dd"),
            totalSlots,
            bookedSlots,
            availableSlots,
            availabilityPercent,
            loadLevel);

        await cache.SetAsync(PulseCacheKey, pulse, TimeSpan.FromSeconds(30), ct);
        return Results.Ok(pulse);
    }

    private static async Task<IResult> GetDoctorPortalDoctors(
        ClaimsPrincipal principal,
        IDbConnectionFactory dbFactory,
        CancellationToken ct)
    {
        var sub = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(sub, out var userId)) return Results.Unauthorized();

        var isShared = DoctorPortalAccess.IsSharedPortalUser(principal);
        var sharedEmails = SeedData.SharedPortalDoctorEmails
            .Select(e => e.ToLowerInvariant())
            .ToArray();

        using var conn = await dbFactory.OpenConnectionAsync(ct);
        const string sql = """
            SELECT d."Id", d."UserId", d."SpecialtyId",
                   s."Name" AS "SpecialtyName", s."NameAr" AS "SpecialtyNameAr",
                   d."FullName", d."FullNameAr", d."Bio", d."BioAr", d."RoomNumber",
                   d."ConsultationFee", d."YearsExperience", d."Rating", d."ReviewCount",
                   d."AvatarUrl", d."IsActive"
            FROM "Doctors" d
            INNER JOIN "Specialties" s ON s."Id" = d."SpecialtyId"
            INNER JOIN "Users" u ON u."Id" = d."UserId"
            WHERE (d."UserId" = @UserId)
               OR (@IsShared = true AND u."Email" = ANY(@SharedEmails))
            ORDER BY CASE WHEN u."Email" = @PrimaryEmail THEN 0 ELSE 1 END, d."FullName";
            """;

        var list = (await conn.QueryAsync<DoctorDto>(sql, new
        {
            UserId = userId,
            IsShared = isShared,
            SharedEmails = sharedEmails,
            PrimaryEmail = SeedData.SharedPortalDoctorEmail
        })).ToList();

        return Results.Ok(list);
    }

    private static async Task<IResult> GetDoctorById(
        Guid id,
        ClaimsPrincipal principal,
        IDbConnectionFactory dbFactory,
        CancellationToken ct)
    {
        var allowInactive = principal.IsInRole(ClinicRoles.Admin);
        using var conn = await dbFactory.OpenConnectionAsync(ct);
        const string sql = """
            SELECT d."Id", d."UserId", d."SpecialtyId",
                   s."Name" AS "SpecialtyName", s."NameAr" AS "SpecialtyNameAr",
                   d."FullName", d."FullNameAr", d."Bio", d."BioAr", d."RoomNumber",
                   d."ConsultationFee", d."YearsExperience", d."Rating", d."ReviewCount",
                   d."AvatarUrl", d."IsActive"
            FROM "Doctors" d
            INNER JOIN "Specialties" s ON s."Id" = d."SpecialtyId"
            WHERE d."Id" = @Id AND (@AllowInactive = true OR d."IsActive" = true);
            """;

        var doc = await conn.QueryFirstOrDefaultAsync<DoctorDto>(sql, new { Id = id, AllowInactive = allowInactive });
        return doc is null ? Results.NotFound() : Results.Ok(doc);
    }

    private static async Task<IResult> GetDoctorSchedule(Guid id, AppDbContext db, CancellationToken ct)
    {
        var schedules = await db.DoctorSchedules.AsNoTracking()
            .Where(s => s.DoctorId == id)
            .OrderBy(s => s.DayOfWeek)
            .Select(s => new DoctorScheduleDto(
                s.DayOfWeek,
                s.StartTime.ToString("HH:mm"),
                s.EndTime.ToString("HH:mm"),
                s.SlotMinutes,
                s.IsWorkingDay))
            .ToListAsync(ct);

        return Results.Ok(schedules);
    }

    private static async Task<IResult> CreateSpecialty(
        CreateSpecialtyRequest request,
        AppDbContext db,
        RedisCacheHelper cache,
        IClinicRealtimeNotifier realtime,
        CancellationToken ct)
    {
        var slug = request.Slug.Trim().ToLowerInvariant();
        if (await db.Specialties.AnyAsync(s => s.Slug == slug, ct))
        {
            return Results.Conflict(new { detail = "Specialty slug already exists." });
        }

        var specialty = Specialty.Create(request.Name, request.NameAr ?? request.Name, slug);
        db.Specialties.Add(specialty);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return Results.Conflict(new { detail = "Specialty slug already exists." });
        }
        await cache.RemoveAsync(SpecialtiesCacheKey, ct);
        await cache.RemoveAsync(PulseCacheKey, ct);
        await realtime.NotifyDirectoryChangedAsync(null, ct);

        return Results.Created($"/api/directory/specialties/{specialty.Id}",
            new SpecialtyDto(specialty.Id, specialty.Name, specialty.NameAr, specialty.Slug, 0));
    }

    private static async Task<IResult> CreateDoctor(
        CreateDoctorRequest request,
        AppDbContext db,
        IPasswordHasher<User> hasher,
        RedisCacheHelper cache,
        IClinicRealtimeNotifier realtime,
        CancellationToken ct)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        if (await db.Users.AnyAsync(u => u.Email == email, ct))
        {
            return Results.Conflict(new { detail = "User email already exists." });
        }

        var specialty = await db.Specialties.AsNoTracking().FirstOrDefaultAsync(s => s.Id == request.SpecialtyId, ct);
        if (specialty is null)
        {
            return Results.BadRequest(new { detail = "Invalid SpecialtyId." });
        }

        var user = User.Create(email, request.FullName, ClinicRoles.Doctor);
        var hash = hasher.HashPassword(user, request.Password);
        user = User.Create(email, request.FullName, ClinicRoles.Doctor, hash);
        db.Users.Add(user);

        var doctor = Doctor.Create(
            user.Id, specialty.Id, request.FullName, request.FullNameAr ?? request.FullName,
            request.Bio, request.RoomNumber, request.ConsultationFee, request.YearsExperience,
            bioAr: request.BioAr);
        db.Doctors.Add(doctor);

        // Default 7-day schedule (Sun-Thu 09:00-17:00 working, Fri-Sat off)
        foreach (DayOfWeek day in Enum.GetValues<DayOfWeek>())
        {
            var isWork = day is not (DayOfWeek.Friday or DayOfWeek.Saturday);
            db.DoctorSchedules.Add(DoctorSchedule.Create(doctor.Id, day, new TimeOnly(9, 0), new TimeOnly(17, 0), 30, isWork));
        }

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return Results.Conflict(new { detail = "User email already exists." });
        }
        await cache.RemoveAsync(DoctorsCacheKey, ct);
        await cache.RemoveAsync(SpecialtiesCacheKey, ct);
        await cache.RemoveAsync(PulseCacheKey, ct);
        await realtime.NotifyDirectoryChangedAsync(doctor.Id, ct);

        return Results.Created($"/api/directory/doctors/{doctor.Id}", new DoctorDto(
            doctor.Id, doctor.UserId, specialty.Id, specialty.Name, specialty.NameAr,
            doctor.FullName, doctor.FullNameAr, doctor.Bio, doctor.BioAr, doctor.RoomNumber,
            doctor.ConsultationFee, doctor.YearsExperience, doctor.Rating, doctor.ReviewCount,
            doctor.AvatarUrl, doctor.IsActive));
    }

    private static async Task<IResult> ToggleDoctorActive(
        Guid id,
        AppDbContext db,
        RedisCacheHelper cache,
        IClinicRealtimeNotifier realtime,
        CancellationToken ct)
    {
        var doctor = await db.Doctors.FirstOrDefaultAsync(d => d.Id == id, ct);
        if (doctor is null) return Results.NotFound();

        doctor.SetActive(!doctor.IsActive);
        await db.SaveChangesAsync(ct);
        await cache.RemoveAsync(DoctorsCacheKey, ct);
        await cache.RemoveAsync(SpecialtiesCacheKey, ct);
        await cache.RemoveAsync(PulseCacheKey, ct);
        await realtime.NotifyDirectoryChangedAsync(doctor.Id, ct);

        return Results.Ok(new { doctor.Id, doctor.IsActive });
    }

    private static async Task<IResult> UploadDoctorAvatar(
        Guid id,
        IFormFile file,
        AppDbContext db,
        IFileStorageService storage,
        RedisCacheHelper cache,
        IClinicRealtimeNotifier realtime,
        CancellationToken ct)
    {
        var doctor = await db.Doctors.FirstOrDefaultAsync(d => d.Id == id, ct);
        if (doctor is null) return Results.NotFound();

        var (validated, error) = await FileUploadValidator.ValidateImageAsync(file, 5 * 1024 * 1024, ct);
        if (validated is null)
        {
            return Results.BadRequest(new { detail = error });
        }

        var oldAvatar = doctor.AvatarUrl;
        var uploaded = await storage.UploadAsync(file, "doctor-avatars", validated.CanonicalExtension, isPrivate: false, ct: ct);
        doctor.UpdateAvatar(uploaded.Url);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch
        {
            await storage.DeleteAsync(uploaded.Url, uploaded.Provider, CancellationToken.None);
            throw;
        }
        await storage.DeleteAsync(oldAvatar, null, ct);
        await cache.RemoveAsync(DoctorsCacheKey, ct);
        await realtime.NotifyDirectoryChangedAsync(doctor.Id, ct);

        return Results.Ok(new { doctor.Id, doctor.AvatarUrl, uploaded.Provider });
    }

    private static async Task<IResult> DeleteDoctorAvatar(
        Guid id,
        AppDbContext db,
        IFileStorageService storage,
        RedisCacheHelper cache,
        IClinicRealtimeNotifier realtime,
        CancellationToken ct)
    {
        var doctor = await db.Doctors.FirstOrDefaultAsync(d => d.Id == id, ct);
        if (doctor is null) return Results.NotFound();

        var oldAvatar = doctor.AvatarUrl;
        doctor.ClearAvatar();
        await db.SaveChangesAsync(ct);
        await storage.DeleteAsync(oldAvatar, null, ct);
        await cache.RemoveAsync(DoctorsCacheKey, ct);
        await realtime.NotifyDirectoryChangedAsync(doctor.Id, ct);

        return Results.Ok(new { doctor.Id, doctor.AvatarUrl });
    }

    private static async Task<IResult> UpdateSchedule(
        Guid id,
        UpdateScheduleRequest request,
        AppDbContext db,
        RedisCacheHelper cache,
        IClinicRealtimeNotifier realtime,
        ClaimsPrincipal principal,
        CancellationToken ct)
    {
        var doctor = await db.Doctors
            .Include(d => d.User)
            .Include(d => d.Schedules)
            .FirstOrDefaultAsync(d => d.Id == id, ct);
        if (doctor is null) return Results.NotFound();

        var sub = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        var uid = Guid.TryParse(sub, out var parsed) ? parsed : (Guid?)null;
        if (!DoctorPortalAccess.CanManageDoctor(principal, uid, doctor.UserId, doctor.User.Email))
        {
            return Results.Forbid();
        }

        foreach (var item in request.Days)
        {
            var start = TimeOnly.Parse(item.StartTime);
            var end = TimeOnly.Parse(item.EndTime);
            var existing = doctor.Schedules.FirstOrDefault(s => s.DayOfWeek == item.DayOfWeek);
            if (existing is null)
            {
                db.DoctorSchedules.Add(DoctorSchedule.Create(doctor.Id, item.DayOfWeek, start, end, item.SlotMinutes, item.IsWorkingDay));
            }
            else
            {
                existing.Update(start, end, item.SlotMinutes, item.IsWorkingDay);
            }
        }

        await db.SaveChangesAsync(ct);
        await cache.RemoveAsync(PulseCacheKey, ct);
        await realtime.NotifyDirectoryChangedAsync(doctor.Id, ct);
        var updated = doctor.Schedules
            .OrderBy(s => s.DayOfWeek)
            .Select(s => new DoctorScheduleDto(
                s.DayOfWeek,
                s.StartTime.ToString("HH:mm"),
                s.EndTime.ToString("HH:mm"),
                s.SlotMinutes,
                s.IsWorkingDay))
            .ToList();
        return Results.Ok(updated);
    }
}
