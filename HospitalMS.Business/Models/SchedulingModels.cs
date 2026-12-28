namespace HospitalMS.Business.Models;

/// <summary>One bookable time. Only that it is free is said, never who or what fills the other times.</summary>
/// <param name="Label">The start in hospital time, for example "09:30".</param>
public sealed record AvailableTime(DateTime StartUtc, DateTime EndUtc, string Label);

/// <summary>The free times of a doctor on one day.</summary>
/// <param name="Date">In hospital time.</param>
/// <param name="HasHours">False when no hours are set for the doctor, so that other times can be booked as well.</param>
/// <param name="Note">Why there are none, in words that patients may read.</param>
public sealed record AvailableDay(
    DateOnly Date, string TimeZone, bool HasHours, int DurationMinutes, IReadOnlyList<AvailableTime> Times, string? Note);

/// <summary>A day in the overview that a date is picked from.</summary>
public sealed record AvailableDaySummary(DateOnly Date, int FreeTimes);

/// <summary>A stretch of a day in which a doctor cannot be booked, for the staff calendar.</summary>
public sealed record UnavailablePeriod(DateTime StartUtc, DateTime EndUtc, string Label);

public sealed record WorkingTime(DateTime StartUtc, DateTime EndUtc);

/// <param name="Work">When the doctor works, without breaks and time off; the whole day when no hours are set.</param>
public sealed record DoctorDayResponse(
    DateOnly Date, bool HasHours, IReadOnlyList<UnavailablePeriod> Unavailable, IReadOnlyList<AvailableTime> FreeTimes,
    IReadOnlyList<WorkingTime> Work);

/// <param name="Start">Hospital time.</param>
/// <param name="End">Hospital time; 00:00 is the end of the day.</param>
public sealed record SchedulePeriodModel(DayOfWeek DayOfWeek, TimeOnly Start, TimeOnly End, string Kind = "Work");

public sealed record SaveDoctorScheduleRequest(
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo,
    int SlotMinutes,
    bool IsActive,
    IReadOnlyList<SchedulePeriodModel> Periods,
    uint? Version = null);

public sealed record DoctorScheduleResponse(
    Guid Id, Guid DoctorUserId, DateOnly EffectiveFrom, DateOnly? EffectiveTo, int SlotMinutes, bool IsActive,
    IReadOnlyList<SchedulePeriodModel> Periods, uint Version);

public sealed record AddDateChangeRequest(
    DateOnly StartDate, DateOnly? EndDate, string Kind, TimeOnly? Start = null, TimeOnly? End = null, string? Note = null);

public sealed record DateChangeResponse(
    Guid Id, DateOnly StartDate, DateOnly EndDate, string Kind, TimeOnly? Start, TimeOnly? End, string? Note, string CreatedByName);

public sealed record DoctorLeaveResponse(DateOnly StartDate, DateOnly EndDate);

public sealed record DoctorScheduleOverview(
    Guid DoctorUserId, string DoctorName, string? Specialization, bool IsActive,
    IReadOnlyList<DoctorScheduleResponse> Schedules,
    IReadOnlyList<DateChangeResponse> DateChanges,
    IReadOnlyList<DoctorLeaveResponse> Leave);

public sealed record DoctorScheduleSummary(
    Guid DoctorUserId, string DoctorName, string? Specialization, bool HasHoursToday, string Today, int AffectedAppointments);

/// <summary>An upcoming appointment at a time when its doctor no longer works.</summary>
public sealed record AffectedAppointment(
    Guid Id, Guid DoctorUserId, string DoctorName, string PatientName, string PatientMrn, string? PatientPhone,
    DateTime ScheduledAtUtc, int DurationMinutes, string Status, string Problem);
