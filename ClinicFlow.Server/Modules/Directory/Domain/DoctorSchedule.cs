namespace ClinicFlow.Server.Modules.Directory.Domain;

public sealed class DoctorSchedule
{
    private DoctorSchedule() { }

    public Guid Id { get; private set; }
    public Guid DoctorId { get; private set; }
    public Doctor Doctor { get; private set; } = null!;
    public DayOfWeek DayOfWeek { get; private set; }
    public TimeOnly StartTime { get; private set; }
    public TimeOnly EndTime { get; private set; }
    public int SlotMinutes { get; private set; } = 30;
    public bool IsWorkingDay { get; private set; } = true;

    public static DoctorSchedule Create(
        Guid doctorId,
        DayOfWeek dayOfWeek,
        TimeOnly startTime,
        TimeOnly endTime,
        int slotMinutes = 30,
        bool isWorkingDay = true)
    {
        if (isWorkingDay && endTime <= startTime)
            throw new ArgumentException("EndTime must be after StartTime.");
        if (slotMinutes is < 10 or > 120)
            throw new ArgumentOutOfRangeException(nameof(slotMinutes));

        return new DoctorSchedule
        {
            Id = Guid.CreateVersion7(),
            DoctorId = doctorId,
            DayOfWeek = dayOfWeek,
            StartTime = startTime,
            EndTime = endTime,
            SlotMinutes = slotMinutes,
            IsWorkingDay = isWorkingDay
        };
    }

    public void Update(TimeOnly startTime, TimeOnly endTime, int slotMinutes, bool isWorkingDay)
    {
        if (isWorkingDay && endTime <= startTime)
            throw new ArgumentException("EndTime must be after StartTime.");
        if (slotMinutes is < 10 or > 120)
            throw new ArgumentOutOfRangeException(nameof(slotMinutes), "SlotMinutes must be between 10 and 120.");
        StartTime = startTime;
        EndTime = endTime;
        SlotMinutes = slotMinutes;
        IsWorkingDay = isWorkingDay;
    }
}
