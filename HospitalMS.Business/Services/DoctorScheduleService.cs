using HospitalMS.Business.Models;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Constants;
using HospitalMS.Common.Time;
using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace HospitalMS.Business.Services;

public interface IDoctorScheduleService
{
    Task<IReadOnlyList<DoctorScheduleSummary>> GetSummariesAsync(CancellationToken cancellationToken = default);
    Task<DoctorScheduleOverview> GetAsync(Guid doctorUserId, CancellationToken cancellationToken = default);

    /// <summary>Creates a schedule, or replaces one when <paramref name="scheduleId"/> is given.</summary>
    Task<DoctorScheduleResponse> SaveAsync(Guid doctorUserId, Guid? scheduleId, SaveDoctorScheduleRequest request, CancellationToken cancellationToken = default);
    Task<Guid> AddDateChangeAsync(Guid doctorUserId, AddDateChangeRequest request, CancellationToken cancellationToken = default);
    Task RemoveDateChangeAsync(Guid doctorUserId, Guid changeId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Upcoming appointments that no longer fit the hours, time off or leave of their doctor. They are only
    /// listed: staff decide with the patient whether to move or cancel them.
    /// </summary>
    Task<IReadOnlyList<AffectedAppointment>> GetAffectedAsync(Guid? doctorUserId = null, CancellationToken cancellationToken = default);
}

/// <summary>
/// Admins change every doctor's hours, doctors their own. Reception also records time off and other hours
/// for single dates, because it takes the call.
/// </summary>
public sealed class DoctorScheduleService(
    HospitalDbContext dbContext, IAvailabilityService availability, HospitalClock clock, ICurrentUser currentUser) : IDoctorScheduleService
{
    private const int MaxNoteLength = 500;
    private const int AffectedDays = 365;

    public async Task<IReadOnlyList<DoctorScheduleSummary>> GetSummariesAsync(CancellationToken cancellationToken = default)
    {
        var doctors = await dbContext.Users.AsNoTracking()
            .Where(u => u.IsActive && u.Role == UserRoles.Doctor)
            .Select(u => new { u.Id, u.FirstName, u.LastName, u.Username, u.Specialization })
            .ToListAsync(cancellationToken);
        var calendars = await availability.GetCalendarsAsync(doctors.Select(d => d.Id).ToArray(), clock.Today, clock.Today, cancellationToken);
        var affected = (await GetAffectedAsync(null, cancellationToken)).CountBy(a => a.DoctorUserId).ToDictionary();

        return doctors.Select(d =>
            {
                var today = calendars[d.Id].Day(clock.Today);
                return new DoctorScheduleSummary(
                    d.Id, PersonName.Of(d.FirstName, d.LastName, d.Username), d.Specialization, today.HasHours,
                    today.Work.Count == 0 ? AvailabilityService.Describe(today.Away)
                        : today.HasHours ? string.Join(", ", today.Work.Select(w => $"{Time(w.Start):HH:mm}–{Time(w.End):HH:mm}"))
                        : "No hours set: can be booked at any time",
                    affected.GetValueOrDefault(d.Id));
            })
            .OrderBy(d => d.DoctorName, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public async Task<DoctorScheduleOverview> GetAsync(Guid doctorUserId, CancellationToken cancellationToken = default)
    {
        var doctor = await dbContext.Users.AsNoTracking()
            .SingleOrDefaultAsync(u => u.Id == doctorUserId && u.Role == UserRoles.Doctor, cancellationToken)
            ?? throw new KeyNotFoundException($"Doctor '{doctorUserId}' was not found.");
        var schedules = await dbContext.DoctorSchedules.AsNoTracking().Include(s => s.Periods)
            .Where(s => s.DoctorUserId == doctorUserId)
            .OrderByDescending(s => s.IsActive).ThenByDescending(s => s.EffectiveFrom)
            .ToListAsync(cancellationToken);
        var today = clock.Today;
        var changes = await dbContext.DoctorDateChanges.AsNoTracking().Include(c => c.CreatedByUser)
            .Where(c => c.DoctorUserId == doctorUserId && c.EndDate >= today)
            .OrderBy(c => c.StartDate).ThenBy(c => c.StartMinute)
            .ToListAsync(cancellationToken);
        var todayUtc = today.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var leave = await dbContext.LeaveRequests.AsNoTracking()
            .Where(l => l.EmployeeRecord.UserId == doctorUserId && l.Status == LeaveRequestStatus.Approved && l.EndDate >= todayUtc)
            .OrderBy(l => l.StartDate)
            .Select(l => new { l.StartDate, l.EndDate })
            .ToListAsync(cancellationToken);

        return new DoctorScheduleOverview(
            doctor.Id, PersonName.Of(doctor), doctor.Specialization, doctor.IsActive,
            schedules.Select(ToResponse).ToArray(),
            changes.Select(c => new DateChangeResponse(
                c.Id, c.StartDate, c.EndDate, c.Kind,
                c.StartMinute is { } start ? Time(start) : null, c.EndMinute is { } end ? Time(end) : null,
                c.Note, PersonName.Of(c.CreatedByUser))).ToArray(),
            leave.Select(l => new DoctorLeaveResponse(DateOnly.FromDateTime(l.StartDate), DateOnly.FromDateTime(l.EndDate))).ToArray());
    }

    public async Task<DoctorScheduleResponse> SaveAsync(
        Guid doctorUserId, Guid? scheduleId, SaveDoctorScheduleRequest request, CancellationToken cancellationToken = default)
    {
        if (currentUser.Role != UserRoles.Admin && !(currentUser.Role == UserRoles.Doctor && currentUser.Id == doctorUserId))
            throw new UnauthorizedAccessException("Only an administrator or the doctor can change weekly hours.");
        if (request.EffectiveTo < request.EffectiveFrom)
            throw new ArgumentException("The last day cannot be before the first day.");
        if (request.SlotMinutes is < 5 or > 240)
            throw new ArgumentException("Choose a slot length between 5 and 240 minutes.");
        var periods = CheckPeriods(request.Periods);

        await using var transaction = await dbContext.BeginLockedAsync([$"schedule:{doctorUserId}"], cancellationToken);
        await CheckDoctorAsync(doctorUserId, cancellationToken);

        // One schedule per date, so there is never a question which hours count.
        if (request.IsActive && await dbContext.DoctorSchedules.AnyAsync(
                s => s.DoctorUserId == doctorUserId && s.IsActive && s.Id != scheduleId
                  && (request.EffectiveTo == null || s.EffectiveFrom <= request.EffectiveTo)
                  && (s.EffectiveTo == null || s.EffectiveTo >= request.EffectiveFrom), cancellationToken))
            throw new InvalidOperationException("Another active schedule covers some of these dates. End it or make it inactive first.");

        DoctorSchedule schedule;
        if (scheduleId is { } id)
        {
            schedule = await dbContext.DoctorSchedules.Include(s => s.Periods)
                .SingleOrDefaultAsync(s => s.Id == id && s.DoctorUserId == doctorUserId, cancellationToken)
                ?? throw new KeyNotFoundException($"Schedule '{id}' was not found.");
            if (request.Version is { } seen && seen != schedule.Version)
                throw new InvalidOperationException("Someone else changed this schedule in the meantime. Reload the page and try again.");
            schedule.UpdatedAtUtc = DateTime.UtcNow;
            schedule.Periods.Clear();
        }
        else
        {
            schedule = new DoctorSchedule { DoctorUserId = doctorUserId };
            dbContext.DoctorSchedules.Add(schedule);
        }

        schedule.EffectiveFrom = request.EffectiveFrom;
        schedule.EffectiveTo = request.EffectiveTo;
        schedule.SlotMinutes = request.SlotMinutes;
        schedule.IsActive = request.IsActive;
        foreach (var period in periods)
        {
            period.ScheduleId = schedule.Id;
            dbContext.Add(period);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        if (transaction is not null) await transaction.CommitAsync(cancellationToken);
        return ToResponse(schedule);
    }

    private static List<DoctorSchedulePeriod> CheckPeriods(IReadOnlyList<SchedulePeriodModel>? periods)
    {
        if (periods is null || !periods.Any(p => p.Kind == SchedulePeriodKind.Work))
            throw new ArgumentException("Add at least one working period.");
        if (periods.Count > 70) throw new ArgumentException("There are too many periods.");

        var result = new List<DoctorSchedulePeriod>();
        foreach (var period in periods)
        {
            if (!Enum.IsDefined(period.DayOfWeek) || !SchedulePeriodKind.All.Contains(period.Kind))
                throw new ArgumentException("Choose a day and a kind from the list.");
            var (start, end) = Minutes(period.Start, period.End, period.DayOfWeek.ToString());
            result.Add(new DoctorSchedulePeriod { DayOfWeek = period.DayOfWeek, Kind = period.Kind, StartMinute = start, EndMinute = end });
        }

        foreach (var day in result.GroupBy(p => p.DayOfWeek))
        {
            foreach (var kind in day.GroupBy(p => p.Kind))
            {
                var ordered = kind.OrderBy(p => p.StartMinute).ToList();
                for (var i = 1; i < ordered.Count; i++)
                    if (ordered[i].StartMinute < ordered[i - 1].EndMinute)
                        throw new ArgumentException($"{day.Key}: two {(kind.Key == SchedulePeriodKind.Work ? "working periods" : "breaks")} overlap.");
            }

            var work = DoctorCalendar.Merge(day.Where(p => p.Kind == SchedulePeriodKind.Work).Select(p => new Interval<int>(p.StartMinute, p.EndMinute)));
            if (day.Any(p => p.Kind == SchedulePeriodKind.Break && !work.Any(w => w.Contains(new(p.StartMinute, p.EndMinute)))))
                throw new ArgumentException($"{day.Key}: a break has to be within the working hours.");
        }
        return result;
    }

    public async Task<Guid> AddDateChangeAsync(Guid doctorUserId, AddDateChangeRequest request, CancellationToken cancellationToken = default)
    {
        CheckMayChangeDates(doctorUserId);
        if (!DateChangeKind.All.Contains(request.Kind)) throw new ArgumentException("Choose time off or other hours.");
        var end = request.EndDate ?? request.StartDate;
        if (end < request.StartDate) throw new ArgumentException("The last day cannot be before the first day.");
        if (end < clock.Today) throw new ArgumentException("Choose a date from today on.");
        if (end > request.StartDate.AddDays(366)) throw new ArgumentException("Choose at most one year.");
        if (request.Start.HasValue != request.End.HasValue) throw new ArgumentException("Give both times, or none for the whole day.");
        if (request.Kind == DateChangeKind.OtherHours && request.Start is null) throw new ArgumentException("Give the hours for this date.");
        var note = request.Note?.Trim();
        if (note?.Length > MaxNoteLength) throw new ArgumentException($"The note can be at most {MaxNoteLength} characters long.");
        (int Start, int End)? minutes = request.Start is { } from && request.End is { } to ? Minutes(from, to, "Date change") : null;

        await using var transaction = await dbContext.BeginLockedAsync([$"schedule:{doctorUserId}"], cancellationToken);
        await CheckDoctorAsync(doctorUserId, cancellationToken);

        if (request.Kind == DateChangeKind.OtherHours && await dbContext.DoctorDateChanges.AnyAsync(
                c => c.DoctorUserId == doctorUserId && c.Kind == DateChangeKind.OtherHours
                  && c.StartDate <= end && c.EndDate >= request.StartDate
                  && c.StartMinute < minutes!.Value.End && c.EndMinute > minutes.Value.Start, cancellationToken))
            throw new InvalidOperationException("Other hours are already set for some of this time.");

        var change = new DoctorDateChange
        {
            DoctorUserId = doctorUserId,
            StartDate = request.StartDate,
            EndDate = end,
            Kind = request.Kind,
            StartMinute = minutes?.Start,
            EndMinute = minutes?.End,
            Note = string.IsNullOrEmpty(note) ? null : note,
            CreatedByUserId = currentUser.Id
        };
        dbContext.DoctorDateChanges.Add(change);
        await dbContext.SaveChangesAsync(cancellationToken);
        if (transaction is not null) await transaction.CommitAsync(cancellationToken);
        return change.Id;
    }

    public async Task RemoveDateChangeAsync(Guid doctorUserId, Guid changeId, CancellationToken cancellationToken = default)
    {
        CheckMayChangeDates(doctorUserId);
        var change = await dbContext.DoctorDateChanges
            .SingleOrDefaultAsync(c => c.Id == changeId && c.DoctorUserId == doctorUserId, cancellationToken)
            ?? throw new KeyNotFoundException($"Date change '{changeId}' was not found.");
        if (change.EndDate < clock.Today)
            throw new InvalidOperationException("This change is in the past and stays on record.");

        dbContext.DoctorDateChanges.Remove(change); // the audit trail keeps its content
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<AffectedAppointment>> GetAffectedAsync(Guid? doctorUserId = null, CancellationToken cancellationToken = default)
    {
        var now = clock.UtcNow;
        var until = now.AddDays(AffectedDays);
        var upcoming = await dbContext.Appointments.AsNoTracking()
            .Where(a => (doctorUserId == null || a.DoctorUserId == doctorUserId)
                     && (a.Status == AppointmentStatus.Scheduled || a.Status == AppointmentStatus.Confirmed)
                     && a.ScheduledAtUtc > now && a.ScheduledAtUtc < until)
            .OrderBy(a => a.ScheduledAtUtc)
            .Select(a => new
            {
                a.Id, a.DoctorUserId, a.ScheduledAtUtc, a.DurationMinutes, a.Status,
                DoctorFirst = a.DoctorUser.FirstName, DoctorLast = a.DoctorUser.LastName, a.DoctorUser.Username,
                a.Patient.FirstName, a.Patient.LastName, a.Patient.MedicalRecordNumber, a.Patient.PhoneNumber
            })
            .ToListAsync(cancellationToken);
        if (upcoming.Count == 0) return [];

        var calendars = await availability.GetCalendarsAsync(
            upcoming.Select(a => a.DoctorUserId).Distinct().ToArray(), clock.Today, clock.LocalDate(until), cancellationToken);
        return upcoming
            .Select(a => (Row: a, Reason: calendars[a.DoctorUserId].Check(a.ScheduledAtUtc, a.ScheduledAtUtc.AddMinutes(a.DurationMinutes))))
            .Where(a => a.Reason != AwayReason.None)
            .Select(a => new AffectedAppointment(
                a.Row.Id, a.Row.DoctorUserId, PersonName.Of(a.Row.DoctorFirst, a.Row.DoctorLast, a.Row.Username),
                $"{a.Row.FirstName} {a.Row.LastName}", a.Row.MedicalRecordNumber, a.Row.PhoneNumber,
                a.Row.ScheduledAtUtc, a.Row.DurationMinutes, a.Row.Status, AvailabilityService.Describe(a.Reason)))
            .ToArray();
    }

    private void CheckMayChangeDates(Guid doctorUserId)
    {
        if (currentUser.Role is not (UserRoles.Admin or UserRoles.Receptionist)
            && !(currentUser.Role == UserRoles.Doctor && currentUser.Id == doctorUserId))
            throw new UnauthorizedAccessException("Doctors can only change their own dates.");
    }

    private async Task CheckDoctorAsync(Guid doctorUserId, CancellationToken cancellationToken)
    {
        if (!await dbContext.Users.AnyAsync(u => u.Id == doctorUserId && u.IsActive && u.Role == UserRoles.Doctor, cancellationToken))
            throw new KeyNotFoundException($"Doctor '{doctorUserId}' was not found.");
    }

    /// <summary>As an end, 00:00 means midnight at the end of the day.</summary>
    private static (int Start, int End) Minutes(TimeOnly start, TimeOnly end, string what)
    {
        var (from, to) = (start.Hour * 60 + start.Minute, end.Hour * 60 + end.Minute);
        if (to == 0) to = DoctorSchedulePeriod.EndOfDay;
        if (from >= to) throw new ArgumentException($"{what}: the end has to be after the start.");
        return (from, to);
    }

    private static TimeOnly Time(int minute) => new(minute / 60 % 24, minute % 60);

    private static DoctorScheduleResponse ToResponse(DoctorSchedule s) => new(
        s.Id, s.DoctorUserId, s.EffectiveFrom, s.EffectiveTo, s.SlotMinutes, s.IsActive,
        s.Periods.OrderBy(p => p.DayOfWeek).ThenBy(p => p.StartMinute)
            .Select(p => new SchedulePeriodModel(p.DayOfWeek, Time(p.StartMinute), Time(p.EndMinute), p.Kind)).ToArray(),
        s.Version);
}
