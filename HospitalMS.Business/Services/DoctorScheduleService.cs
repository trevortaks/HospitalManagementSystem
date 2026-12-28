using HospitalMS.Business.Models;
using HospitalMS.Common.Constants;
using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace HospitalMS.Business.Services;

public sealed class DoctorScheduleService(HospitalDbContext dbContext, HospitalTime time) : IDoctorScheduleService
{
    public const int MaxDays = 31;

    private const int MaxShifts = 28;
    private const int MaxReasonLength = 200;
    private const int MaxTimeOffDays = 366;
    private const int MinutesPerDay = 24 * 60;
    private const int MinutesPerWeek = 7 * MinutesPerDay;

    private const string Away = "The doctor is away at that time. Please choose another.";
    private const string NotWorking = "The doctor does not work at that time. Please choose another.";

    private readonly record struct Period(DateTime Start, DateTime End)
    {
        public bool Overlaps(DateTime start, DateTime end) => Start < end && End > start;
        public bool Contains(DateTime start, DateTime end) => Start <= start && End >= end;
    }

    public async Task<DoctorScheduleResponse?> GetAsync(Guid doctorUserId, CancellationToken cancellationToken = default)
    {
        var doctor = await dbContext.Users.AsNoTracking()
            .SingleOrDefaultAsync(u => u.Id == doctorUserId && u.Role == UserRoles.Doctor, cancellationToken);
        if (doctor is null) return null;

        var now = DateTime.UtcNow;
        var hours = await GetHoursAsync(doctorUserId, cancellationToken);
        var timeOff = await GetTimeOffAsync(doctorUserId, now, DateTime.MaxValue, cancellationToken);
        return new DoctorScheduleResponse(
            doctorUserId,
            $"{doctor.FirstName} {doctor.LastName}".Trim() is { Length: > 0 } name ? name : doctor.Username,
            [.. hours.OrderBy(h => ((int)h.DayOfWeek + 6) % 7).ThenBy(h => h.StartTime).Select(h => new WorkingHours(h.DayOfWeek, h.StartTime, h.EndTime))],
            timeOff,
            await GetConflictsAsync(doctorUserId, hours, timeOff, now, cancellationToken));
    }

    public async Task SetWorkingHoursAsync(Guid doctorUserId, SetWorkingHoursRequest request, CancellationToken cancellationToken = default)
    {
        await RequireDoctorAsync(doctorUserId, cancellationToken);
        CheckHours(request.Hours);

        dbContext.DoctorWorkingHours.RemoveRange(
            await dbContext.DoctorWorkingHours.Where(h => h.DoctorUserId == doctorUserId).ToListAsync(cancellationToken));
        dbContext.DoctorWorkingHours.AddRange(request.Hours.Select(h => new DoctorWorkingHours
        {
            DoctorUserId = doctorUserId, DayOfWeek = h.Day, StartTime = h.Start, EndTime = h.End
        }));
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<Guid> AddTimeOffAsync(
        Guid doctorUserId, Guid createdByUserId, AddTimeOffRequest request, CancellationToken cancellationToken = default)
    {
        await RequireDoctorAsync(doctorUserId, cancellationToken);
        var start = AppointmentBooking.AsUtc(request.StartsAtUtc);
        var end = AppointmentBooking.AsUtc(request.EndsAtUtc);
        var reason = request.Reason?.Trim();
        if (end <= start) throw new ArgumentException("The end must be after the start.");
        if (end <= DateTime.UtcNow) throw new ArgumentException("This time has already passed.");
        if (end - start > TimeSpan.FromDays(MaxTimeOffDays)) throw new ArgumentException("Time off can last at most one year.");
        if (reason?.Length > MaxReasonLength) throw new ArgumentException($"The reason can be at most {MaxReasonLength} characters long.");

        var timeOff = new DoctorTimeOff
        {
            DoctorUserId = doctorUserId,
            StartsAtUtc = start,
            EndsAtUtc = end,
            Reason = string.IsNullOrEmpty(reason) ? null : reason,
            CreatedByUserId = createdByUserId
        };
        dbContext.DoctorTimeOff.Add(timeOff);
        await dbContext.SaveChangesAsync(cancellationToken);
        return timeOff.Id;
    }

    public async Task<bool> RemoveTimeOffAsync(Guid doctorUserId, Guid timeOffId, CancellationToken cancellationToken = default)
    {
        var timeOff = await dbContext.DoctorTimeOff
            .SingleOrDefaultAsync(t => t.Id == timeOffId && t.DoctorUserId == doctorUserId, cancellationToken);
        if (timeOff is null) return false;
        dbContext.DoctorTimeOff.Remove(timeOff);
        await dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<DoctorAvailabilityResponse?> GetAvailabilityAsync(
        Guid doctorUserId, DateOnly from, int days, int durationMinutes,
        Guid? patientId = null, Guid? movingAppointmentId = null, CancellationToken cancellationToken = default)
    {
        if (days is < 1 or > MaxDays) throw new ArgumentException($"Ask for 1 to {MaxDays} days.");
        if (from < time.Today.AddDays(-1) || from > time.Today.AddDays(AppointmentBooking.MaxDaysAhead))
            throw new ArgumentException("Choose a date that can be booked.");
        AppointmentBooking.CheckDuration(durationMinutes);
        if (!await dbContext.Users.AnyAsync(
                u => u.Id == doctorUserId && u.IsActive && u.Role == UserRoles.Doctor, cancellationToken))
            return null;

        var start = time.StartOf(from);
        var end = time.StartOf(from.AddDays(days));
        var hours = await GetHoursAsync(doctorUserId, cancellationToken);
        var away = (await GetTimeOffAsync(doctorUserId, start, end.AddDays(1), cancellationToken))
            .Select(t => new Period(t.StartsAtUtc, t.EndsAtUtc)).ToList();

        var earliest = start.AddDays(-1); // longer than any appointment
        var latest = end.AddDays(1);
        var busy = (await AppointmentBooking.Open(dbContext)
                .Where(a => (a.DoctorUserId == doctorUserId || a.PatientId == patientId)
                         && !(a.Id == movingAppointmentId && a.PatientId == patientId)
                         && a.ScheduledAtUtc > earliest && a.ScheduledAtUtc < latest)
                .Select(a => new { a.ScheduledAtUtc, a.DurationMinutes })
                .ToListAsync(cancellationToken))
            .Select(a => new Period(a.ScheduledAtUtc, a.ScheduledAtUtc.AddMinutes(a.DurationMinutes)))
            .ToList();

        var free = FreeStarts(ShiftsBetween(hours, from.AddDays(-1), from.AddDays(days)), away, busy, TimeSpan.FromMinutes(durationMinutes))
            .ToLookup(time.DateOf);
        return new DoctorAvailabilityResponse(doctorUserId, hours.Count > 0,
            [.. Enumerable.Range(0, days).Select(from.AddDays).Select(date => new DayAvailability(
                date,
                away.Any(p => p.Contains(time.StartOf(date), time.StartOf(date.AddDays(1)))),
                [.. free[date].Order()]))]);
    }

    public async Task<string?> FindProblemAsync(
        Guid doctorUserId, DateTime startUtc, DateTime endUtc, bool emergency, CancellationToken cancellationToken = default)
    {
        if ((await GetTimeOffAsync(doctorUserId, startUtc, endUtc, cancellationToken)).Count > 0) return Away;
        if (emergency) return null;
        return IsWithinHours(await GetHoursAsync(doctorUserId, cancellationToken), startUtc, endUtc) ? null : NotWorking;
    }

    private async Task RequireDoctorAsync(Guid doctorUserId, CancellationToken cancellationToken)
    {
        if (!await dbContext.Users.AnyAsync(u => u.Id == doctorUserId && u.Role == UserRoles.Doctor, cancellationToken))
            throw new KeyNotFoundException($"Doctor '{doctorUserId}' was not found.");
    }

    private static void CheckHours(IReadOnlyList<WorkingHours> hours)
    {
        if (hours.Count > MaxShifts) throw new ArgumentException($"Enter at most {MaxShifts} shifts.");
        if (hours.Any(h => !Enum.IsDefined(h.Day))) throw new ArgumentException("Choose a day of the week.");

        var shifts = hours
            .Select(h =>
            {
                var start = (int)h.Day * MinutesPerDay + (int)h.Start.ToTimeSpan().TotalMinutes;
                return (h.Day, Start: start, End: start + (int)Length(h.Start, h.End).TotalMinutes);
            })
            .OrderBy(s => s.Start)
            .ToList();
        for (var i = 0; i < shifts.Count; i++)
        {
            // The last shift of the week is followed by the first of the next one.
            var next = i + 1 < shifts.Count ? shifts[i + 1].Start : shifts[0].Start + MinutesPerWeek;
            if (shifts[i].End > next)
                throw new ArgumentException($"Two shifts overlap around {shifts[i].Day}. Check the times.");
        }
    }

    private static TimeSpan Length(TimeOnly start, TimeOnly end) =>
        end == start ? TimeSpan.FromDays(1) : end - start; // subtracting goes around midnight

    private Task<List<DoctorWorkingHours>> GetHoursAsync(Guid doctorUserId, CancellationToken cancellationToken) =>
        dbContext.DoctorWorkingHours.AsNoTracking().Where(h => h.DoctorUserId == doctorUserId).ToListAsync(cancellationToken);

    /// <summary>Time off and approved leave that touch a period, by start.</summary>
    private async Task<IReadOnlyList<TimeOffResponse>> GetTimeOffAsync(
        Guid doctorUserId, DateTime startUtc, DateTime endUtc, CancellationToken cancellationToken)
    {
        var timeOff = await dbContext.DoctorTimeOff.AsNoTracking()
            .Where(t => t.DoctorUserId == doctorUserId && t.StartsAtUtc < endUtc && t.EndsAtUtc > startUtc)
            .Select(t => new TimeOffResponse(t.Id, t.StartsAtUtc, t.EndsAtUtc, t.Reason))
            .ToListAsync(cancellationToken);

        // Leave is kept as whole days: the first and last day at midnight, whatever the zone. Look a few days
        // wider than needed and compare again once the days are turned into hospital time.
        var leaveEnd = startUtc.AddDays(-3);
        var leave = await dbContext.LeaveRequests.AsNoTracking()
            .Where(l => l.EmployeeRecord.UserId == doctorUserId && l.Status == LeaveRequestStatus.Approved && l.EndDate > leaveEnd)
            .Select(l => new { l.StartDate, l.EndDate })
            .ToListAsync(cancellationToken);
        timeOff.AddRange(leave
            .Select(l => new TimeOffResponse(
                null,
                time.StartOf(DateOnly.FromDateTime(l.StartDate)),
                time.StartOf(DateOnly.FromDateTime(l.EndDate).AddDays(1)),
                "Leave"))
            .Where(t => t.StartsAtUtc < endUtc && t.EndsAtUtc > startUtc));

        return [.. timeOff.OrderBy(t => t.StartsAtUtc)];
    }

    private async Task<IReadOnlyList<ScheduleConflict>> GetConflictsAsync(
        Guid doctorUserId, List<DoctorWorkingHours> hours, IReadOnlyList<TimeOffResponse> timeOff, DateTime now, CancellationToken cancellationToken)
    {
        var booked = await dbContext.Appointments.AsNoTracking()
            .Where(a => a.DoctorUserId == doctorUserId && a.ScheduledAtUtc > now
                     && (a.Status == AppointmentStatus.Scheduled || a.Status == AppointmentStatus.Confirmed))
            .OrderBy(a => a.ScheduledAtUtc)
            .Select(a => new { a.Id, a.ScheduledAtUtc, a.DurationMinutes, a.Type, a.Patient.FirstName, a.Patient.LastName })
            .ToListAsync(cancellationToken);

        return [.. from a in booked
                   let end = a.ScheduledAtUtc.AddMinutes(a.DurationMinutes)
                   let away = timeOff.Any(t => t.StartsAtUtc < end && t.EndsAtUtc > a.ScheduledAtUtc)
                   where away || (a.Type != AppointmentType.Emergency && !IsWithinHours(hours, a.ScheduledAtUtc, end))
                   select new ScheduleConflict(a.Id, a.ScheduledAtUtc, a.DurationMinutes, $"{a.FirstName} {a.LastName}",
                       away ? "During time off" : "Outside working hours")];
    }

    private bool IsWithinHours(List<DoctorWorkingHours> hours, DateTime startUtc, DateTime endUtc) =>
        hours.Count == 0
        || ShiftsBetween(hours, time.DateOf(startUtc).AddDays(-1), time.DateOf(endUtc)).Any(p => p.Contains(startUtc, endUtc));

    /// <summary>The shifts that start on these days, with shifts that follow each other without a break joined.</summary>
    private List<Period> ShiftsBetween(List<DoctorWorkingHours> hours, DateOnly from, DateOnly to)
    {
        var joined = new List<Period>();
        for (var date = from; date <= to; date = date.AddDays(1))
        {
            foreach (var h in hours.Where(h => h.DayOfWeek == date.DayOfWeek).OrderBy(h => h.StartTime))
            {
                var start = date.ToDateTime(h.StartTime);
                var shift = new Period(time.ToUtc(start), time.ToUtc(start + Length(h.StartTime, h.EndTime)));
                if (joined.Count > 0 && joined[^1].End >= shift.Start)
                    joined[^1] = joined[^1] with { End = shift.End };
                else
                    joined.Add(shift);
            }
        }
        return joined;
    }

    private static IEnumerable<DateTime> FreeStarts(List<Period> shifts, List<Period> away, List<Period> busy, TimeSpan length)
    {
        var now = DateTime.UtcNow;
        foreach (var shift in shifts)
        {
            for (var start = shift.Start; start + length <= shift.End; start += length)
            {
                var end = start + length;
                if (start > now && !away.Any(p => p.Overlaps(start, end)) && !busy.Any(p => p.Overlaps(start, end)))
                    yield return start;
            }
        }
    }
}
