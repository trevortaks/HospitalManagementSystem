using HospitalMS.Business.Models;
using HospitalMS.Common.Constants;
using HospitalMS.Common.Time;
using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace HospitalMS.Business.Services;

/// <summary>Settings for doctors without hours of their own, from the "Scheduling" section.</summary>
public sealed class SchedulingOptions
{
    public const string Section = "Scheduling";

    /// <summary>The length of a slot unless the doctor's schedule or the Settings page says otherwise.</summary>
    public int DefaultSlotMinutes { get; set; } = 30;

    /// <summary>Free times are suggested between these hours; staff and patients may still ask for others.</summary>
    public TimeOnly DefaultOpensAt { get; set; } = new(8, 0);
    public TimeOnly DefaultClosesAt { get; set; } = new(17, 0);

    /// <summary>Whether patients get a number for the day when they check in.</summary>
    public bool QueueNumbers { get; set; } = true;

    public static SchedulingOptions FromConfiguration(IConfiguration configuration)
    {
        var options = configuration.GetSection(Section).Get<SchedulingOptions>() ?? new SchedulingOptions();
        options.DefaultSlotMinutes = Math.Clamp(options.DefaultSlotMinutes, 5, 240);
        return options;
    }
}

public interface IAvailabilityService
{
    /// <summary>Whether the doctor works during this time. Says nothing about other appointments.</summary>
    Task<AwayReason> CheckAsync(Guid doctorUserId, DateTime startUtc, DateTime endUtc, CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<Guid, DoctorCalendar>> GetCalendarsAsync(
        IReadOnlyCollection<Guid> doctorUserIds, DateOnly from, DateOnly to, CancellationToken cancellationToken = default);

    /// <summary>
    /// The times that can be booked on a day. <see cref="IAppointmentScheduler"/> checks again when one is
    /// chosen, because someone else may have been faster.
    /// </summary>
    Task<AvailableDay> GetDayAsync(AvailabilityQuery query, DateOnly date, SchedulingPolicy policy, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AvailableDaySummary>> GetDaysAsync(
        AvailabilityQuery query, DateOnly from, int days, SchedulingPolicy policy, CancellationToken cancellationToken = default);

    /// <summary>The free and the unavailable parts of days, for the staff calendar.</summary>
    Task<IReadOnlyList<DoctorDayResponse>> GetDoctorDaysAsync(Guid doctorUserId, DateOnly from, DateOnly to, CancellationToken cancellationToken = default);
}

/// <param name="DurationMinutes">Null takes the length of the doctor's slots.</param>
/// <param name="PatientId">Leaves out times at which this patient is busy.</param>
/// <param name="ExceptAppointmentId">The appointment being moved, which is not in its own way.</param>
public sealed record AvailabilityQuery(
    Guid DoctorUserId, int? DurationMinutes = null, Guid? PatientId = null, Guid? ExceptAppointmentId = null);

public sealed class AvailabilityService(HospitalDbContext dbContext, HospitalClock clock, SchedulingOptions options, AppointmentPolicy rules) : IAvailabilityService
{
    public const int MaxDays = 42;

    public async Task<AwayReason> CheckAsync(
        Guid doctorUserId, DateTime startUtc, DateTime endUtc, CancellationToken cancellationToken = default)
    {
        var calendars = await GetCalendarsAsync(
            [doctorUserId], clock.LocalDate(startUtc), clock.LocalDate(endUtc), cancellationToken);
        return calendars[doctorUserId].Check(startUtc, endUtc);
    }

    public async Task<IReadOnlyDictionary<Guid, DoctorCalendar>> GetCalendarsAsync(
        IReadOnlyCollection<Guid> doctorUserIds, DateOnly from, DateOnly to, CancellationToken cancellationToken = default)
    {
        var schedules = await dbContext.DoctorSchedules.AsNoTracking()
            .Include(s => s.Periods)
            .Where(s => doctorUserIds.Contains(s.DoctorUserId) && s.IsActive
                     && s.EffectiveFrom <= to && (s.EffectiveTo == null || s.EffectiveTo >= from))
            .OrderBy(s => s.EffectiveFrom)
            .ToListAsync(cancellationToken);
        var changes = await dbContext.DoctorDateChanges.AsNoTracking()
            .Where(c => doctorUserIds.Contains(c.DoctorUserId) && c.StartDate <= to && c.EndDate >= from)
            .ToListAsync(cancellationToken);
        var leave = await GetLeaveAsync(doctorUserIds, from, to, cancellationToken);

        return doctorUserIds.Distinct().ToDictionary(id => id, id => new DoctorCalendar(
            clock, rules.SlotMinutes,
            schedules.Where(s => s.DoctorUserId == id).ToList(),
            changes.Where(c => c.DoctorUserId == id).ToList(),
            leave.Where(l => l.DoctorUserId == id).Select(l => l.Days).ToList()));
    }

    /// <summary>
    /// Approved leave from HR. Its dates are calendar days stored as midnight UTC, whatever the hospital's
    /// time zone, and the last day is included.
    /// </summary>
    private async Task<List<(Guid DoctorUserId, Interval<DateOnly> Days)>> GetLeaveAsync(
        IReadOnlyCollection<Guid> doctorUserIds, DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        var fromUtc = from.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var toUtc = to.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var rows = await dbContext.LeaveRequests.AsNoTracking()
            .Where(l => l.Status == LeaveRequestStatus.Approved
                     && doctorUserIds.Contains(l.EmployeeRecord.UserId)
                     && l.StartDate < toUtc && l.EndDate >= fromUtc)
            .Select(l => new { l.EmployeeRecord.UserId, l.StartDate, l.EndDate })
            .ToListAsync(cancellationToken);
        return rows.Select(l => (l.UserId, new Interval<DateOnly>(DateOnly.FromDateTime(l.StartDate), DateOnly.FromDateTime(l.EndDate)))).ToList();
    }

    public async Task<AvailableDay> GetDayAsync(
        AvailabilityQuery query, DateOnly date, SchedulingPolicy policy, CancellationToken cancellationToken = default)
    {
        var (calendar, busy) = await LoadAsync(query, date, date, policy, cancellationToken);
        var day = calendar.Day(date);
        var minutes = query.DurationMinutes ?? day.SlotMinutes;
        var times = FreeTimes(calendar, day, minutes, busy, policy);

        var note = times.Count > 0 ? null
            : date < clock.Today ? "This day is over."
            : policy.MaxDaysAhead is { } max && date > clock.Today.AddDays(max) ? $"Choose a date within the next {max} days."
            : day.Work.Count == 0 ? (policy.ForPatient ? "The doctor is not available on this day." : Describe(day.Away))
            : "There are no free times left on this day.";
        return new AvailableDay(date, clock.ZoneName, day.HasHours, minutes, times, note);
    }

    public async Task<IReadOnlyList<AvailableDaySummary>> GetDaysAsync(
        AvailabilityQuery query, DateOnly from, int days, SchedulingPolicy policy, CancellationToken cancellationToken = default)
    {
        if (days is < 1 or > MaxDays) throw new ArgumentException($"Ask for 1 to {MaxDays} days.");
        var to = from.AddDays(days - 1);
        var (calendar, busy) = await LoadAsync(query, from, to, policy, cancellationToken);
        return Enumerable.Range(0, days).Select(i => calendar.Day(from.AddDays(i)))
            .Select(day => new AvailableDaySummary(
                day.Date, FreeTimes(calendar, day, query.DurationMinutes ?? day.SlotMinutes, busy, policy).Count))
            .ToArray();
    }

    public async Task<IReadOnlyList<DoctorDayResponse>> GetDoctorDaysAsync(
        Guid doctorUserId, DateOnly from, DateOnly to, CancellationToken cancellationToken = default)
    {
        if (to < from || to > from.AddDays(MaxDays - 1)) throw new ArgumentException($"Ask for 1 to {MaxDays} days.");
        var (calendar, busy) = await LoadAsync(new AvailabilityQuery(doctorUserId), from, to, SchedulingPolicy.Staff, cancellationToken);

        var result = new List<DoctorDayResponse>();
        for (var date = from; date <= to; date = date.AddDays(1))
        {
            var day = calendar.Day(date);
            var (startUtc, endUtc) = clock.Day(date);
            var work = calendar.WorkUtc(day).ToList();
            IReadOnlyList<UnavailablePeriod> unavailable;
            if (day.Work.Count == 0)
            {
                unavailable = [new UnavailablePeriod(startUtc, endUtc, Describe(day.Away))];
            }
            else
            {
                // Between the first and the last working time; before and after is simply not the working day.
                unavailable = DoctorCalendar.Subtract([new Interval<DateTime>(work[0].Start, work[^1].End)], work)
                    .Select(gap => new UnavailablePeriod(gap.Start, gap.End, "Not available")).ToArray();
            }
            result.Add(new DoctorDayResponse(date, day.HasHours, unavailable, FreeTimes(calendar, day, day.SlotMinutes, busy, SchedulingPolicy.Staff),
                [.. work.Select(w => new WorkingTime(w.Start, w.End))]));
        }
        return result;
    }

    public static string Describe(AwayReason reason) => reason switch
    {
        AwayReason.Leave => "The doctor is on leave.",
        AwayReason.TimeOff => "The doctor is not available.",
        _ => "The doctor does not work at this time."
    };

    private async Task<(DoctorCalendar Calendar, IReadOnlyList<Interval<DateTime>> Busy)> LoadAsync(
        AvailabilityQuery query, DateOnly from, DateOnly to, SchedulingPolicy policy, CancellationToken cancellationToken)
    {
        if (query.DurationMinutes is { } minutes && (minutes < policy.MinMinutes || minutes > policy.MaxMinutes))
            throw new ArgumentException($"Choose a duration between {policy.MinMinutes} and {policy.MaxMinutes} minutes.");
        if (from.Year is < 2000 or > 2200 || to.Year > 2200)
            throw new ArgumentException("Choose a valid date.");
        if (!await dbContext.Users.AnyAsync(
                u => u.Id == query.DoctorUserId && u.IsActive && u.Role == UserRoles.Doctor, cancellationToken))
            throw new KeyNotFoundException($"Doctor '{query.DoctorUserId}' was not found.");

        var calendars = await GetCalendarsAsync([query.DoctorUserId], from, to, cancellationToken);

        var earliest = clock.Day(from).FromUtc.AddMinutes(-AppointmentTimes.LookBackMinutes);
        var latest = clock.Day(to).ToUtc;
        var busy = await dbContext.Appointments.AsNoTracking()
            .Where(a => (a.DoctorUserId == query.DoctorUserId || (query.PatientId != null && a.PatientId == query.PatientId))
                     && a.Id != query.ExceptAppointmentId
                     && a.Status != AppointmentStatus.Cancelled && a.Status != AppointmentStatus.NoShow
                     && a.ScheduledAtUtc > earliest && a.ScheduledAtUtc < latest)
            .Select(a => new { a.ScheduledAtUtc, a.DurationMinutes })
            .ToListAsync(cancellationToken);
        return (calendars[query.DoctorUserId],
            busy.Select(b => new Interval<DateTime>(b.ScheduledAtUtc, b.ScheduledAtUtc.AddMinutes(b.DurationMinutes))).ToList());
    }

    private List<AvailableTime> FreeTimes(
        DoctorCalendar calendar, DoctorDay day, int minutes, IReadOnlyList<Interval<DateTime>> busy, SchedulingPolicy policy)
    {
        var earliest = clock.UtcNow;
        var latest = policy.MaxDaysAhead is { } days ? clock.UtcNow.AddDays(days) : DateTime.MaxValue;
        // A doctor without hours can be booked around the clock, but nobody wants 48 suggestions.
        if (!day.HasHours)
        {
            var closes = options.DefaultClosesAt == TimeOnly.MinValue ? DoctorSchedulePeriod.EndOfDay : Minute(options.DefaultClosesAt);
            var opens = Minute(options.DefaultOpensAt);
            day = day with
            {
                Work = DoctorCalendar.Subtract(day.Work,
                    [new Interval<int>(0, opens), new Interval<int>(closes, DoctorSchedulePeriod.EndOfDay)])
            };
        }

        var times = new List<AvailableTime>();
        foreach (var work in calendar.WorkUtc(day))
        {
            for (var start = work.Start; start.AddMinutes(minutes) <= work.End; start = start.AddMinutes(day.SlotMinutes))
            {
                var wanted = new Interval<DateTime>(start, start.AddMinutes(minutes));
                if (start < earliest || start > latest || busy.Any(wanted.Overlaps)) continue;
                times.Add(new AvailableTime(wanted.Start, wanted.End, clock.ToLocal(start).ToString(clock.TimeFormat)));
            }
        }
        return times;
    }

    private static int Minute(TimeOnly time) => time.Hour * 60 + time.Minute;
}
