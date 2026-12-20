using ClinicFlow.Server.Common.Data;
using ClinicFlow.Server.Modules.Appointments.Contracts;
using ClinicFlow.Server.Modules.Appointments.Domain;
using Microsoft.EntityFrameworkCore;

namespace ClinicFlow.Server.Modules.Appointments.Services;

public sealed class SlotEngine(AppDbContext db)
{
    public async Task<List<TimeSlotDto>> GetSlotsAsync(Guid doctorId, DateOnly date, CancellationToken ct = default)
    {
        var schedule = await db.DoctorSchedules.AsNoTracking()
            .FirstOrDefaultAsync(s => s.DoctorId == doctorId && s.Doctor.IsActive && s.DayOfWeek == date.DayOfWeek, ct);

        if (schedule is null || !schedule.IsWorkingDay || schedule.SlotMinutes is < 10 or > 120)
        {
            return [];
        }

        var dayStartUtc = new DateTimeOffset(date.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        var dayEndUtc = dayStartUtc.AddDays(1);

        var bookedStarts = await db.Appointments.AsNoTracking()
            .Where(a => a.DoctorId == doctorId
                        && a.StartAtUtc >= dayStartUtc
                        && a.StartAtUtc < dayEndUtc
                        && a.Status != AppointmentStatus.Cancelled)
            .Select(a => a.StartAtUtc)
            .ToListAsync(ct);

        var bookedSet = bookedStarts.Select(t => t.UtcDateTime).ToHashSet();
        var nowUtc = DateTimeOffset.UtcNow;

        var slots = new List<TimeSlotDto>();
        var cursor = schedule.StartTime;
        while (cursor.AddMinutes(schedule.SlotMinutes) <= schedule.EndTime)
        {
            var slotStart = new DateTimeOffset(date.ToDateTime(cursor), TimeSpan.Zero);
            var slotEnd = slotStart.AddMinutes(schedule.SlotMinutes);
            var isAvailable = slotStart > nowUtc.AddMinutes(-5) && !bookedSet.Contains(slotStart.UtcDateTime);

            slots.Add(new TimeSlotDto(slotStart, slotEnd, cursor.ToString("hh:mm tt"), isAvailable));
            cursor = cursor.AddMinutes(schedule.SlotMinutes);
        }

        return slots;
    }
}
