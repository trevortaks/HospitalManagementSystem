namespace HospitalMS.Business.Models;

/// <summary>One weekly shift, in hospital time. An end at or before the start is on the next day.</summary>
public sealed record WorkingHours(DayOfWeek Day, TimeOnly Start, TimeOnly End);

public sealed record SetWorkingHoursRequest(IReadOnlyList<WorkingHours> Hours);

public sealed record AddTimeOffRequest(DateTime StartsAtUtc, DateTime EndsAtUtc, string? Reason = null);

/// <summary>A time the doctor is away. Approved HR leave has no id here: HR manages it, and its kind stays private.</summary>
public sealed record TimeOffResponse(Guid? Id, DateTime StartsAtUtc, DateTime EndsAtUtc, string? Reason)
{
    public bool IsLeave => Id is null;
}

public sealed record DoctorScheduleResponse(
    Guid DoctorUserId,
    string DoctorName,
    IReadOnlyList<WorkingHours> Hours,
    IReadOnlyList<TimeOffResponse> TimeOff,
    IReadOnlyList<ScheduleConflict> Conflicts);

/// <summary>A booked appointment at a time the doctor no longer works.</summary>
public sealed record ScheduleConflict(Guid AppointmentId, DateTime ScheduledAtUtc, int DurationMinutes, string PatientName, string Problem);

/// <summary>
/// The times that can be booked. A doctor without working hours can be booked at any time that is not taken,
/// so there is no list to choose from.
/// </summary>
public sealed record DoctorAvailabilityResponse(Guid DoctorUserId, bool HasWorkingHours, IReadOnlyList<DayAvailability> Days);

/// <param name="Date">The day in hospital time.</param>
/// <param name="FreeFromUtc">Starts of the free times.</param>
public sealed record DayAvailability(DateOnly Date, bool Away, IReadOnlyList<DateTime> FreeFromUtc);
