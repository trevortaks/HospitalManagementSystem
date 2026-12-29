using System.Linq.Expressions;
using HospitalMS.Business.Models;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Time;
using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace HospitalMS.Business.Services;

public sealed class AppointmentService(
    HospitalDbContext dbContext, IAppointmentScheduler scheduler, IAvailabilityService availability,
    HospitalClock clock, SchedulingOptions options, AppointmentPolicy rules, ICurrentUser currentUser) : IAppointmentService
{
    private const int MaxPageSize = 100;

    public async Task<IReadOnlyList<AppointmentResponse>> GetAllAsync(
        Guid? patientId = null,
        Guid? doctorUserId = null,
        string? status = null,
        DateTime? fromUtc = null,
        DateTime? toUtc = null,
        CancellationToken cancellationToken = default)
    {
        return await Filter(new AppointmentSearch(patientId, doctorUserId, status, fromUtc, toUtc))
            .OrderByDescending(a => a.ScheduledAtUtc)
            .Select(ToResponse)
            .ToListAsync(cancellationToken);
    }

    public async Task<PagedResult<AppointmentResponse>> SearchAsync(
        AppointmentSearch search, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        pageSize = Math.Clamp(pageSize, 1, MaxPageSize);
        page = Math.Max(1, page);
        var query = Filter(search);
        var total = await query.CountAsync(cancellationToken);
        var ordered = search.OldestFirst ? query.OrderBy(a => a.ScheduledAtUtc) : query.OrderByDescending(a => a.ScheduledAtUtc);
        var items = await ordered.ThenBy(a => a.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(ToResponse)
            .ToListAsync(cancellationToken);
        return new PagedResult<AppointmentResponse>(items, total, page, pageSize);
    }

    private IQueryable<Appointment> Filter(AppointmentSearch search)
    {
        var query = dbContext.Appointments.AsNoTracking();
        if (search.PatientId is { } patientId) query = query.Where(a => a.PatientId == patientId);
        if (search.DoctorUserId is { } doctorUserId) query = query.Where(a => a.DoctorUserId == doctorUserId);
        if (!string.IsNullOrWhiteSpace(search.Status)) query = query.Where(a => a.Status == search.Status);
        if (!string.IsNullOrWhiteSpace(search.Type)) query = query.Where(a => a.Type == search.Type);
        if (search.FromUtc is { } fromUtc) query = query.Where(a => a.ScheduledAtUtc >= fromUtc);
        if (search.ToUtc is { } toUtc) query = query.Where(a => a.ScheduledAtUtc < toUtc);
        foreach (var word in (search.Text ?? "").ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries))
            query = query.Where(a =>
                a.Patient.FirstName.ToLower().Contains(word) || a.Patient.LastName.ToLower().Contains(word)
                || a.Patient.MedicalRecordNumber.ToLower().Contains(word)
                || (a.Patient.PhoneNumber != null && a.Patient.PhoneNumber.Contains(word)));
        return query;
    }

    public Task<AppointmentResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        dbContext.Appointments.AsNoTracking().Where(a => a.Id == id).Select(ToResponse).FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<AppointmentStatusChangeResponse>?> GetHistoryAsync(Guid id, CancellationToken cancellationToken = default)
    {
        if (!await dbContext.Appointments.AnyAsync(a => a.Id == id, cancellationToken)) return null;
        var changes = await dbContext.AppointmentStatusChanges.AsNoTracking()
            .Where(c => c.AppointmentId == id)
            .OrderBy(c => c.ChangedAtUtc)
            .Select(c => new { c.FromStatus, c.ToStatus, c.ChangedAtUtc, c.Reason, c.ChangedByUser.FirstName, c.ChangedByUser.LastName, c.ChangedByUser.Username })
            .ToListAsync(cancellationToken);
        return changes.Select(c => new AppointmentStatusChangeResponse(
            c.FromStatus, c.ToStatus, c.ChangedAtUtc, PersonName.Of(c.FirstName, c.LastName, c.Username), c.Reason)).ToArray();
    }

    public async Task<AppointmentResponse> CreateAsync(CreateAppointmentRequest request, CancellationToken cancellationToken = default)
    {
        var appointment = new Appointment
        {
            PatientId = request.PatientId,
            DoctorUserId = request.DoctorUserId,
            ScheduledAtUtc = request.ScheduledAtUtc,
            DurationMinutes = request.DurationMinutes ?? rules.DurationMinutes,
            Type = request.Type,
            Reason = request.Reason,
            Notes = request.Notes
        };

        dbContext.RecordStatus(appointment, AppointmentStatus.Scheduled, currentUser, null, clock.UtcNow);
        dbContext.Appointments.Add(appointment);
        await scheduler.SaveAsync(appointment, SchedulingPolicy.Staff, TellAsync(appointment, NotificationKind.AppointmentBooked), cancellationToken);

        return await LoadAsync(appointment.Id, cancellationToken);
    }

    public async Task<AppointmentResponse> UpdateAsync(Guid id, UpdateAppointmentRequest request, CancellationToken cancellationToken = default)
    {
        var appointment = await dbContext.Appointments.FindAsync([id], cancellationToken)
            ?? throw new KeyNotFoundException($"Appointment '{id}' was not found.");

        if (request.Version is { } seen && seen != appointment.Version)
            throw new InvalidOperationException("Someone else changed this appointment in the meantime. Reload the page and try again.");
        if (AppointmentStatus.IsFinal(appointment.Status))
            throw new InvalidOperationException("This appointment is completed, cancelled or missed, so it can no longer be changed.");

        var doctorUserId = request.DoctorUserId ?? appointment.DoctorUserId;
        var scheduledAtUtc = AppointmentScheduler.AsUtc(request.ScheduledAtUtc);
        var moved = appointment.ScheduledAtUtc != scheduledAtUtc
            || appointment.DurationMinutes != request.DurationMinutes
            || appointment.DoctorUserId != doctorUserId;
        if (moved && !AppointmentStatus.IsUpcoming(appointment.Status))
            throw new InvalidOperationException("The patient has already arrived, so the time and the doctor can no longer be changed.");

        var (before, formerDoctorId) = (appointment.ScheduledAtUtc, appointment.DoctorUserId);
        appointment.ScheduledAtUtc = scheduledAtUtc;
        appointment.DurationMinutes = request.DurationMinutes;
        appointment.DoctorUserId = doctorUserId;
        appointment.Type = request.Type;
        appointment.Reason = request.Reason;
        appointment.Notes = request.Notes;
        appointment.UpdatedAtUtc = clock.UtcNow;

        // Without a new time there is nothing to check, so that notes on an old appointment can still be
        // corrected, even one that overlaps another from before the rules.
        if (moved)
        {
            dbContext.RecordStatus(appointment, appointment.Status, currentUser, DescribeMove(before, scheduledAtUtc, clock), clock.UtcNow);
            // Another length alone is the hospital's own affair.
            await scheduler.SaveAsync(appointment, SchedulingPolicy.Staff, before == scheduledAtUtc && formerDoctorId == doctorUserId ? null
                : TellAsync(appointment, NotificationKind.AppointmentMoved, formerDoctorId), cancellationToken);
        }
        else
        {
            AppointmentScheduler.CheckDetails(appointment);
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        return await LoadAsync(id, cancellationToken);
    }

    /// <summary>Runs in the transaction that saves the appointment, after its time was checked.</summary>
    private Func<CancellationToken, Task> TellAsync(Appointment appointment, string kind, Guid? formerDoctorId = null) =>
        ct => dbContext.TellAboutAppointmentAsync(appointment, kind, currentUser.Id, clock, ct, formerDoctorId);

    internal static string DescribeMove(DateTime fromUtc, DateTime toUtc, HospitalClock clock) => fromUtc == toUtc
        ? "Doctor or duration changed"
        : $"Moved from {clock.ToLocal(fromUtc).ToString(clock.DateTimeFormat)} to {clock.ToLocal(toUtc).ToString(clock.DateTimeFormat)} ({clock.ZoneName})";

    public Task<AppointmentResponse> CancelAsync(Guid id, CancelAppointmentRequest request, CancellationToken cancellationToken = default) =>
        ChangeStatusAsync(id, AppointmentStatus.Cancelled, request.Reason, cancellationToken);

    public Task<AppointmentResponse> PatchStatusAsync(Guid id, PatchAppointmentStatusRequest request, CancellationToken cancellationToken = default)
    {
        // Cancellation goes through CancelAsync so the reason is captured.
        if (request.Status == AppointmentStatus.Cancelled)
            throw new InvalidOperationException("Use the cancel endpoint to cancel an appointment.");
        return ChangeStatusAsync(id, request.Status, request.Reason, cancellationToken);
    }

    private async Task<AppointmentResponse> ChangeStatusAsync(Guid id, string to, string? reason, CancellationToken cancellationToken)
    {
        // Two people who press a button for the same visit take turns, and the second one sees what the first did.
        var checksIn = to == AppointmentStatus.CheckedIn;
        await using (var transaction = await dbContext.BeginLockedAsync(
            checksIn ? [VisitKey(id), QueueKey] : [VisitKey(id)], cancellationToken))
        {
            var appointment = await dbContext.Appointments.FindAsync([id], cancellationToken)
                ?? throw new KeyNotFoundException($"Appointment '{id}' was not found.");
            var from = appointment.Status;
            dbContext.ChangeStatus(appointment, to, currentUser, reason, clock);

            switch (to)
            {
                case AppointmentStatus.CheckedIn when from != AppointmentStatus.InTriage:
                    await SetArrivalAsync(appointment, cancellationToken);
                    break;
                case AppointmentStatus.Scheduled when from == AppointmentStatus.CheckedIn:
                    // The wrong patient was checked in. The history keeps when that was.
                    appointment.ArrivedAtUtc = null;
                    appointment.QueueNumber = null;
                    break;
                case AppointmentStatus.Cancelled:
                    appointment.CancelledReason = reason!.Trim();
                    await dbContext.TellAboutAppointmentAsync(appointment, NotificationKind.AppointmentCancelled, currentUser.Id, clock, cancellationToken);
                    break;
                case AppointmentStatus.InProgress:
                    await OpenEncounterAsync(appointment, cancellationToken);
                    break;
                case AppointmentStatus.Completed:
                    await CloseEncountersAsync(id, cancellationToken);
                    break;
            }

            if (from != AppointmentStatus.NoShow)
            {
                await dbContext.SaveChangesAsync(cancellationToken);
                if (transaction is not null) await transaction.CommitAsync(cancellationToken);
                return await LoadAsync(id, cancellationToken);
            }

            if (appointment.ScheduledAtUtc < clock.UtcNow.AddDays(-1))
                throw new InvalidOperationException("This appointment was missed more than a day ago. Book a new one.");
        }

        // The time was given back, and someone else may have it by now. The appointment is saved like a new booking.
        await scheduler.SaveAsync(
            (await dbContext.Appointments.FindAsync([id], cancellationToken))!, SchedulingPolicy.Reinstate, cancellationToken: cancellationToken);
        return await LoadAsync(id, cancellationToken);
    }

    public async Task<AppointmentResponse> RegisterWalkInAsync(RegisterWalkInRequest request, CancellationToken cancellationToken = default)
    {
        var now = clock.UtcNow;
        var (today, tomorrow) = clock.Day(clock.Today);
        var booked = await dbContext.Appointments.AsNoTracking()
            .Where(a => a.PatientId == request.PatientId && a.DoctorUserId == request.DoctorUserId
                     && a.ScheduledAtUtc >= today && a.ScheduledAtUtc < tomorrow
                     && a.Status != AppointmentStatus.Completed && a.Status != AppointmentStatus.Cancelled && a.Status != AppointmentStatus.NoShow)
            .Select(a => new { a.ScheduledAtUtc, a.Status })
            .FirstOrDefaultAsync(cancellationToken);
        if (booked is not null)
            throw new InvalidOperationException(
                $"This patient already has a visit with this doctor today at {clock.ToLocal(booked.ScheduledAtUtc).ToString(clock.TimeFormat)} ({AppointmentLifecycle.Label(booked.Status).ToLowerInvariant()}). Use that one.");

        // Someone else can take the time between choosing and saving it, so look again then.
        const int attempts = 5;
        for (var attempt = 1; ; attempt++)
        {
            var appointment = new Appointment
            {
                PatientId = request.PatientId,
                DoctorUserId = request.DoctorUserId,
                DurationMinutes = request.DurationMinutes ?? rules.SlotMinutes,
                Type = request.Type,
                Reason = request.Reason,
                IsWalkIn = true
            };
            appointment.ScheduledAtUtc = await FindWalkInTimeAsync(appointment, now, cancellationToken);
            dbContext.RecordStatus(appointment, AppointmentStatus.CheckedIn, currentUser, "Walk-in", now);
            dbContext.Appointments.Add(appointment);
            try
            {
                await scheduler.SaveAsync(appointment, SchedulingPolicy.WalkIn, async ct =>
                {
                    await dbContext.LockAsync(QueueKey, ct);
                    await SetArrivalAsync(appointment, ct);
                }, cancellationToken);
                return await LoadAsync(appointment.Id, cancellationToken);
            }
            catch (InvalidOperationException) when (attempt < attempts)
            {
                dbContext.ChangeTracker.Clear();
            }
        }
    }

    /// <summary>
    /// A walk-in takes the doctor's next free time, so it never overlaps a booking. When the working hours
    /// are full it goes behind them: nobody is sent away because the calendar is. The queue goes by arrival.
    /// </summary>
    private async Task<DateTime> FindWalkInTimeAsync(Appointment walkIn, DateTime nowUtc, CancellationToken cancellationToken)
    {
        if (walkIn.DurationMinutes < SchedulingPolicy.Staff.MinMinutes || walkIn.DurationMinutes > SchedulingPolicy.Staff.MaxMinutes)
            return nowUtc; // SaveAsync explains what is wrong

        var start = new DateTime(nowUtc.Ticks - nowUtc.Ticks % TimeSpan.TicksPerMinute, DateTimeKind.Utc);
        var (from, until) = (start.AddMinutes(-AppointmentTimes.LookBackMinutes), start.AddDays(1));
        var rows = await dbContext.Appointments.AsNoTracking()
            .Where(a => (a.DoctorUserId == walkIn.DoctorUserId || a.PatientId == walkIn.PatientId)
                     && a.Status != AppointmentStatus.Cancelled && a.Status != AppointmentStatus.NoShow
                     && a.ScheduledAtUtc > from && a.ScheduledAtUtc < until)
            .Select(a => new { a.ScheduledAtUtc, a.DurationMinutes })
            .ToListAsync(cancellationToken);
        var busy = rows.Select(r => new Interval<DateTime>(r.ScheduledAtUtc, r.ScheduledAtUtc.AddMinutes(r.DurationMinutes))).ToList();

        var days = new[] { clock.Today, clock.Today.AddDays(1) };
        var calendar = (await availability.GetCalendarsAsync([walkIn.DoctorUserId], days[0], days[1], cancellationToken))[walkIn.DoctorUserId];
        if (calendar.Day(days[0]).Away is AwayReason.Leave or AwayReason.TimeOff)
            throw new InvalidOperationException($"{AvailabilityService.Describe(calendar.Day(days[0]).Away)} Choose another doctor.");

        // A free time begins now, when another visit ends, or when working time begins.
        var candidates = busy.Select(b => b.End).Concat(days.SelectMany(d => calendar.WorkUtc(calendar.Day(d))).Select(w => w.Start))
            .Append(start).Where(t => t >= start && t < until).Distinct().Order()
            .Select(t => new Interval<DateTime>(t, t.AddMinutes(walkIn.DurationMinutes)))
            .Where(t => !busy.Any(t.Overlaps))
            .Select(t => (t.Start, Reason: calendar.Check(t.Start, t.End)))
            .ToList();

        var endOfToday = clock.Day(days[0]).ToUtc;
        var inHours = candidates.Where(c => c.Reason == AwayReason.None && c.Start < endOfToday).ToList();
        if (inHours.Count > 0) return inHours[0].Start;
        var afterHours = candidates.Where(c => c.Reason is AwayReason.None or AwayReason.OutsideHours).ToList();
        if (afterHours.Count > 0) return afterHours[0].Start;
        throw new InvalidOperationException("The doctor has no time left today. Choose another doctor.");
    }

    /// <summary>Call while holding the lock on the queue, so that no number is given twice.</summary>
    private async Task SetArrivalAsync(Appointment appointment, CancellationToken cancellationToken)
    {
        appointment.ArrivedAtUtc = clock.UtcNow;
        if (!options.QueueNumbers) return;
        var (from, to) = clock.Day(clock.Today);
        var last = await dbContext.Appointments
            .Where(a => a.ArrivedAtUtc >= from && a.ArrivedAtUtc < to && a.Id != appointment.Id)
            .MaxAsync(a => a.QueueNumber, cancellationToken);
        appointment.QueueNumber = (last ?? 0) + 1;
    }

    /// <summary>Starting the consultation opens its encounter, so the doctor can write notes and order at once.</summary>
    private async Task OpenEncounterAsync(Appointment appointment, CancellationToken cancellationToken)
    {
        if (await dbContext.ClinicalEncounters.AnyAsync(e => e.AppointmentId == appointment.Id && !e.IsClosed, cancellationToken)) return;
        dbContext.ClinicalEncounters.Add(EncounterService.NewFor(appointment));
    }

    /// <summary>Completing the visit closes its encounter, just as closing the encounter completes the visit.</summary>
    private async Task CloseEncountersAsync(Guid appointmentId, CancellationToken cancellationToken)
    {
        var open = await dbContext.ClinicalEncounters
            .Where(e => e.AppointmentId == appointmentId && !e.IsClosed)
            .ToListAsync(cancellationToken);
        foreach (var encounter in open)
        {
            encounter.IsClosed = true;
            encounter.EndedAtUtc = encounter.UpdatedAtUtc = clock.UtcNow;
        }
        if (open.FirstOrDefault() is { } visited)
            await dbContext.ChargeConsultationAsync(visited, currentUser.Id, cancellationToken);
    }

    /// <summary>Everything that changes the state of one visit takes turns on this.</summary>
    internal static string VisitKey(Guid appointmentId) => $"visit:{appointmentId}";
    private string QueueKey => $"queue:{clock.Today:yyyy-MM-dd}";

    private async Task<AppointmentResponse> LoadAsync(Guid id, CancellationToken cancellationToken) =>
        await GetByIdAsync(id, cancellationToken) ?? throw new KeyNotFoundException($"Appointment '{id}' was not found.");

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var appointment = await dbContext.Appointments.FindAsync([id], cancellationToken)
            ?? throw new KeyNotFoundException($"Appointment '{id}' was not found.");

        // Deleting is for mistakes. Once the patient came, the visit is part of their record.
        if (appointment.ArrivedAtUtc is not null
            || appointment.Status is not (AppointmentStatus.Scheduled or AppointmentStatus.Confirmed or AppointmentStatus.Cancelled or AppointmentStatus.NoShow)
            || await dbContext.AppointmentVitals.AnyAsync(v => v.AppointmentId == id, cancellationToken)
            || await dbContext.ClinicalEncounters.AnyAsync(e => e.AppointmentId == id, cancellationToken))
            throw new InvalidOperationException("This visit took place and stays on record, so it cannot be deleted.");

        if (AppointmentStatus.IsUpcoming(appointment.Status))
            await dbContext.TellAboutAppointmentAsync(appointment, NotificationKind.AppointmentCancelled, currentUser.Id, clock, cancellationToken);
        dbContext.Appointments.Remove(appointment);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<AppointmentVitalsResponse> RecordVitalsAsync(
        Guid appointmentId, Guid recordedByUserId,
        RecordAppointmentVitalsRequest request, CancellationToken cancellationToken = default)
    {
        var appointment = await dbContext.Appointments.FindAsync([appointmentId], cancellationToken)
            ?? throw new KeyNotFoundException($"Appointment '{appointmentId}' was not found.");

        // Recording vitals never moves the visit on: whoever is working says so with the buttons.
        if (AppointmentStatus.IsFinal(appointment.Status))
            throw new InvalidOperationException(
                $"This visit is {AppointmentLifecycle.Label(appointment.Status).ToLowerInvariant()}, so its vitals can no longer be changed.");
        CheckVitals(request);

        var existing = await dbContext.AppointmentVitals
            .FirstOrDefaultAsync(v => v.AppointmentId == appointmentId, cancellationToken);

        if (existing is not null)
        {
            existing.HeightCm              = request.HeightCm ?? existing.HeightCm;
            existing.WeightKg              = request.WeightKg ?? existing.WeightKg;
            existing.TemperatureCelsius    = request.TemperatureCelsius ?? existing.TemperatureCelsius;
            existing.BloodPressureSystolic = request.BloodPressureSystolic ?? existing.BloodPressureSystolic;
            existing.BloodPressureDiastolic= request.BloodPressureDiastolic ?? existing.BloodPressureDiastolic;
            existing.HeartRateBpm          = request.HeartRateBpm ?? existing.HeartRateBpm;
            existing.RespiratoryRate       = request.RespiratoryRate ?? existing.RespiratoryRate;
            existing.OxygenSaturationPct   = request.OxygenSaturationPct ?? existing.OxygenSaturationPct;
            existing.Notes                 = request.Notes ?? existing.Notes;
            existing.RecordedAtUtc         = clock.UtcNow;
            existing.RecordedByUserId      = recordedByUserId;
        }
        else
        {
            existing = new AppointmentVitals
            {
                AppointmentId         = appointmentId,
                RecordedByUserId      = recordedByUserId,
                HeightCm              = request.HeightCm,
                WeightKg              = request.WeightKg,
                TemperatureCelsius    = request.TemperatureCelsius,
                BloodPressureSystolic = request.BloodPressureSystolic,
                BloodPressureDiastolic= request.BloodPressureDiastolic,
                HeartRateBpm          = request.HeartRateBpm,
                RespiratoryRate       = request.RespiratoryRate,
                OxygenSaturationPct   = request.OxygenSaturationPct,
                Notes                 = request.Notes
            };
            dbContext.AppointmentVitals.Add(existing);
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        return await GetVitalsResponseAsync(existing.Id, cancellationToken);
    }

    /// <summary>Catches typing errors that no measurement can give. It says nothing about what is healthy.</summary>
    private static void CheckVitals(RecordAppointmentVitalsRequest r)
    {
        Check("height", r.HeightCm, 300);
        Check("weight", r.WeightKg, 700);
        Check("temperature", r.TemperatureCelsius, 60);
        Check("systolic blood pressure", r.BloodPressureSystolic, 400);
        Check("diastolic blood pressure", r.BloodPressureDiastolic, 300);
        Check("heart rate", r.HeartRateBpm, 500);
        Check("respiratory rate", r.RespiratoryRate, 200);
        Check("oxygen saturation", r.OxygenSaturationPct, 100);
        if (r.Notes?.Length > 1000) throw new ArgumentException("The notes can be at most 1000 characters long.");

        static void Check(string name, decimal? value, decimal max)
        {
            if (value <= 0 || value > max) throw new ArgumentException($"Check the {name}: enter a number above 0 and up to {max}.");
        }
    }

    public async Task<AppointmentVitalsResponse?> GetVitalsAsync(Guid appointmentId, CancellationToken cancellationToken = default)
    {
        var vitals = await dbContext.AppointmentVitals
            .AsNoTracking()
            .Include(v => v.RecordedByUser)
            .FirstOrDefaultAsync(v => v.AppointmentId == appointmentId, cancellationToken);

        return vitals is null ? null : ToVitalsResponse(vitals);
    }

    private async Task<AppointmentVitalsResponse> GetVitalsResponseAsync(Guid vitalsId, CancellationToken ct)
    {
        var vitals = await dbContext.AppointmentVitals
            .AsNoTracking()
            .Include(v => v.RecordedByUser)
            .FirstAsync(v => v.Id == vitalsId, ct);
        return ToVitalsResponse(vitals);
    }

    private static AppointmentVitalsResponse ToVitalsResponse(AppointmentVitals v) => new(
        v.Id, v.AppointmentId, v.RecordedByUserId,
        v.RecordedByUser?.Username ?? string.Empty,
        v.RecordedAtUtc,
        v.HeightCm, v.WeightKg, v.TemperatureCelsius,
        v.BloodPressureSystolic, v.BloodPressureDiastolic,
        v.HeartRateBpm, v.RespiratoryRate, v.OxygenSaturationPct, v.Notes);

    /// <summary>Read in one query, with only the columns that are shown.</summary>
    private static readonly Expression<Func<Appointment, AppointmentResponse>> ToResponse = a => new AppointmentResponse(
        a.Id,
        a.PatientId,
        a.Patient.FirstName + " " + a.Patient.LastName,
        a.Patient.MedicalRecordNumber,
        a.DoctorUserId,
        (a.DoctorUser.FirstName + " " + a.DoctorUser.LastName).Trim() == ""
            ? a.DoctorUser.Username
            : (a.DoctorUser.FirstName + " " + a.DoctorUser.LastName).Trim(),
        a.ScheduledAtUtc,
        a.DurationMinutes,
        a.Status,
        a.Type,
        a.Reason,
        a.Notes,
        a.CancelledReason,
        a.CreatedAtUtc,
        a.UpdatedAtUtc,
        a.PreConsultVitals == null ? null : new AppointmentVitalsResponse(
            a.PreConsultVitals.Id, a.PreConsultVitals.AppointmentId, a.PreConsultVitals.RecordedByUserId,
            a.PreConsultVitals.RecordedByUser.Username, a.PreConsultVitals.RecordedAtUtc,
            a.PreConsultVitals.HeightCm, a.PreConsultVitals.WeightKg, a.PreConsultVitals.TemperatureCelsius,
            a.PreConsultVitals.BloodPressureSystolic, a.PreConsultVitals.BloodPressureDiastolic,
            a.PreConsultVitals.HeartRateBpm, a.PreConsultVitals.RespiratoryRate, a.PreConsultVitals.OxygenSaturationPct,
            a.PreConsultVitals.Notes),
        a.Patient.DateOfBirth,
        a.Version,
        a.ArrivedAtUtc,
        a.QueueNumber,
        a.IsWalkIn);
}
