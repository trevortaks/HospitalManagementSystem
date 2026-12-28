using HospitalMS.Business;
using HospitalMS.Business.Models;

namespace HospitalMS.Web.Models;

/// <summary>One line of the weekly hours form; both times empty means no shift.</summary>
public sealed class ShiftForm
{
    private const int ShiftsPerDay = 2;
    private static readonly DayOfWeek[] Week =
    [
        DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday,
        DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday
    ];

    public DayOfWeek Day { get; set; }
    public TimeOnly? Start { get; set; }
    public TimeOnly? End { get; set; }

    /// <summary>Every day of the week, with its shifts and at least two lines.</summary>
    public static List<ShiftForm> For(IReadOnlyList<WorkingHours> hours) =>
    [
        .. Week.SelectMany(day =>
        {
            var shifts = hours.Where(h => h.Day == day).Select(h => new ShiftForm { Day = day, Start = h.Start, End = h.End }).ToList();
            while (shifts.Count < ShiftsPerDay) shifts.Add(new ShiftForm { Day = day });
            return shifts;
        })
    ];
}

public sealed record DoctorScheduleViewModel(DoctorScheduleResponse Schedule, List<ShiftForm> Shifts, bool CanEdit);

/// <summary>A week of appointments, of one doctor with the times still free, or of everyone.</summary>
public sealed record AppointmentWeekViewModel(
    DateOnly Monday,
    IReadOnlyList<StaffMember> Doctors,
    Guid? DoctorUserId,
    IReadOnlyList<AppointmentResponse> Appointments,
    DoctorAvailabilityResponse? Availability,
    int ConflictCount,
    bool CanBook)
{
    public IEnumerable<DateOnly> Days => Enumerable.Range(0, 7).Select(Monday.AddDays);
}

/// <summary>What the free-times list of a booking form reads: the moment, and the same in hospital time.</summary>
public sealed record FreeTime(DateTime At, string Hospital);

public sealed record FreeTimes(bool HasWorkingHours, IReadOnlyList<FreeTime> Times)
{
    /// <summary>How far ahead the list looks for the next free time.</summary>
    public const int Days = 15;

    public static FreeTimes From(DoctorAvailabilityResponse availability, HospitalTime time) => new(
        availability.HasWorkingHours,
        [.. availability.Days.SelectMany(d => d.FreeFromUtc).Select(at => new FreeTime(at, time.ToLocal(at).ToString("yyyy-MM-ddTHH:mm")))]);
}
