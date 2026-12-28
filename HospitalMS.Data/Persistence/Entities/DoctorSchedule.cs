namespace HospitalMS.Data.Persistence.Entities;

/// <summary>One weekly shift, in hospital time. An end at or before the start is on the next day.</summary>
public sealed class DoctorWorkingHours
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid DoctorUserId { get; set; }
    public DayOfWeek DayOfWeek { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }

    public User DoctorUser { get; set; } = null!;
}

/// <summary>A time a doctor cannot be booked, besides approved leave from HR.</summary>
public sealed class DoctorTimeOff
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid DoctorUserId { get; set; }
    public DateTime StartsAtUtc { get; set; }
    public DateTime EndsAtUtc { get; set; }
    public string? Reason { get; set; }
    public Guid CreatedByUserId { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public User DoctorUser { get; set; } = null!;
    public User CreatedByUser { get; set; } = null!;
}
