namespace HospitalMS.Data.Persistence.Entities;

/// <summary>
/// The weekly hours of a doctor for a range of dates. A doctor without an active one for a date can be
/// booked at any time, as before schedules existed.
/// </summary>
public sealed class DoctorSchedule
{
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>Concurrency token; see <see cref="Appointment.Version"/>.</summary>
    public uint Version { get; set; }
    public Guid DoctorUserId { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public int SlotMinutes { get; set; } = 30;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAtUtc { get; set; }

    public User DoctorUser { get; set; } = null!;
    public ICollection<DoctorSchedulePeriod> Periods { get; set; } = [];

    public bool Covers(DateOnly date) => IsActive && EffectiveFrom <= date && (EffectiveTo is null || date <= EffectiveTo);
}

/// <summary>Working time or a break on one day of the week, in minutes after midnight, hospital time.</summary>
public sealed class DoctorSchedulePeriod
{
    public const int EndOfDay = 24 * 60;

    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ScheduleId { get; set; }
    public DayOfWeek DayOfWeek { get; set; }
    public string Kind { get; set; } = SchedulePeriodKind.Work;
    public int StartMinute { get; set; }
    public int EndMinute { get; set; }

    public DoctorSchedule Schedule { get; set; } = null!;
}

public static class SchedulePeriodKind
{
    public const string Work = "Work";
    public const string Break = "Break";
    public static readonly string[] All = [Work, Break];
}

/// <summary>
/// A change to the weekly hours for certain dates: time off, or other hours than usual. Without times it
/// covers the whole day.
/// </summary>
public sealed class DoctorDateChange
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid DoctorUserId { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public string Kind { get; set; } = DateChangeKind.Unavailable;
    public int? StartMinute { get; set; }
    public int? EndMinute { get; set; }

    /// <summary>For staff only.</summary>
    public string? Note { get; set; }
    public Guid CreatedByUserId { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public User DoctorUser { get; set; } = null!;
    public User CreatedByUser { get; set; } = null!;
}

public static class DateChangeKind
{
    /// <summary>Not working in this time.</summary>
    public const string Unavailable = "Unavailable";

    /// <summary>These hours replace the weekly ones on that date.</summary>
    public const string OtherHours = "OtherHours";
    public static readonly string[] All = [Unavailable, OtherHours];
}
