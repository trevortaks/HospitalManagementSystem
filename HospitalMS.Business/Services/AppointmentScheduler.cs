using HospitalMS.Business.Models;
using HospitalMS.Common.Constants;
using HospitalMS.Common.Time;
using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace HospitalMS.Business.Services;

/// <summary>What differs between bookings by staff and bookings by patients.</summary>
public sealed record SchedulingPolicy(int MinMinutes, int MaxMinutes, int? MaxDaysAhead, bool ForPatient)
{
    public static readonly SchedulingPolicy Staff = new(5, 480, null, ForPatient: false);
    public static readonly SchedulingPolicy Portal = new(5, 120, 180, ForPatient: true);

    /// <summary>How far ahead patients may book is the hospital's choice.</summary>
    public static SchedulingPolicy ForPatients(AppointmentPolicy rules) => Portal with { MaxDaysAhead = rules.BookingHorizonDays };

    /// <summary>
    /// The patient is already here and is seen when the doctor gets to them, so the working hours do not
    /// matter. Leave and time off still do.
    /// </summary>
    public static readonly SchedulingPolicy WalkIn = Staff with { AnyHours = true };

    /// <summary>The visit takes back its own time, which may already have begun.</summary>
    public static readonly SchedulingPolicy Reinstate = Staff with { AllowPast = true };

    public bool AnyHours { get; private init; }
    public bool AllowPast { get; private init; }
}

public interface IAppointmentScheduler
{
    /// <summary>
    /// Saves a new appointment, a new time for an existing one, or one that takes its time back after a
    /// no-show. Every path that puts an appointment on the calendar goes through here. Pending changes in the
    /// same DbContext are saved with it.
    /// </summary>
    /// <param name="beforeSave">Runs after the checks, in the same transaction.</param>
    /// <exception cref="ArgumentException">The time, duration or people are not valid.</exception>
    /// <exception cref="InvalidOperationException">The doctor or the patient is not free.</exception>
    Task SaveAsync(
        Appointment appointment, SchedulingPolicy policy,
        Func<CancellationToken, Task>? beforeSave = null, CancellationToken cancellationToken = default);
}

public sealed class AppointmentScheduler(
    HospitalDbContext dbContext, IAvailabilityService availability, HospitalClock clock) : IAppointmentScheduler
{
    public const int MaxReasonLength = 500;
    public const int MaxNotesLength = 2000;

    /// <summary>Forms are accurate to the minute, so "now" is already a few seconds ago when it arrives.</summary>
    private static readonly TimeSpan PastTolerance = TimeSpan.FromMinutes(1);

    public async Task SaveAsync(
        Appointment appointment, SchedulingPolicy policy,
        Func<CancellationToken, Task>? beforeSave = null, CancellationToken cancellationToken = default)
    {
        appointment.ScheduledAtUtc = AsUtc(appointment.ScheduledAtUtc);
        CheckDetails(appointment);
        CheckTime(appointment, policy);

        // One queue per doctor and per patient: whoever comes second sees what the first one saved.
        await using var transaction = await dbContext.BeginLockedAsync(
            [appointment.DoctorUserId.ToString(), appointment.PatientId.ToString()], cancellationToken);

        await CheckPeopleAsync(appointment, policy, cancellationToken);
        await CheckHoursAsync(appointment, policy, cancellationToken);
        await CheckOverlapAsync(appointment, policy, cancellationToken);

        if (beforeSave is not null) await beforeSave(cancellationToken);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.ExclusionViolation })
        {
            throw new InvalidOperationException("That time has just been taken. Please choose another.");
        }
        if (transaction is not null) await transaction.CommitAsync(cancellationToken);
    }

    internal static DateTime AsUtc(DateTime value) =>
        value.Kind == DateTimeKind.Local ? value.ToUniversalTime() : DateTime.SpecifyKind(value, DateTimeKind.Utc);

    public static void CheckDetails(Appointment appointment)
    {
        if (!AppointmentType.All.Contains(appointment.Type))
            throw new ArgumentException("Choose an appointment type from the list.");
        if (appointment.Reason?.Length > MaxReasonLength)
            throw new ArgumentException($"The reason can be at most {MaxReasonLength} characters long.");
        if (appointment.Notes?.Length > MaxNotesLength)
            throw new ArgumentException($"The notes can be at most {MaxNotesLength} characters long.");
    }

    private void CheckTime(Appointment appointment, SchedulingPolicy policy)
    {
        if (appointment.DurationMinutes < policy.MinMinutes || appointment.DurationMinutes > policy.MaxMinutes)
            throw new ArgumentException($"Choose a duration between {policy.MinMinutes} and {policy.MaxMinutes} minutes.");
        if (!policy.AllowPast && appointment.ScheduledAtUtc < clock.UtcNow - PastTolerance)
            throw new ArgumentException("Choose a date and time in the future.");
        // Without a limit of their own, staff still cannot book a mistyped year.
        var maxDays = policy.MaxDaysAhead ?? 5 * 366;
        if (appointment.ScheduledAtUtc > clock.UtcNow.AddDays(maxDays))
            throw new ArgumentException(policy.MaxDaysAhead is null
                ? "Choose a date within the next 5 years."
                : $"Choose a date within the next {maxDays} days.");
    }

    private async Task CheckPeopleAsync(Appointment appointment, SchedulingPolicy policy, CancellationToken cancellationToken)
    {
        var doctor = await dbContext.Users.AsNoTracking()
            .Where(u => u.Id == appointment.DoctorUserId)
            .Select(u => new { u.IsActive, u.Role })
            .SingleOrDefaultAsync(cancellationToken);
        if (doctor is not { IsActive: true, Role: UserRoles.Doctor })
        {
            if (dbContext.Entry(appointment).State == EntityState.Added)
                throw new ArgumentException("Choose a doctor from the list.");
            throw new InvalidOperationException(policy.ForPatient
                ? "This doctor no longer takes appointments. Cancel this one and book another."
                : "This doctor no longer takes appointments. Cancel this one and book another with an active doctor.");
        }

        if (!await dbContext.Patients.AnyAsync(p => p.Id == appointment.PatientId, cancellationToken))
            throw new ArgumentException("Choose a patient from the list.");
    }

    /// <summary>A date change is how staff allow a time outside the usual hours, so there is no way around this check.</summary>
    private async Task CheckHoursAsync(Appointment appointment, SchedulingPolicy policy, CancellationToken cancellationToken)
    {
        var reason = await availability.CheckAsync(
            appointment.DoctorUserId, appointment.ScheduledAtUtc, appointment.EndsAtUtc, cancellationToken);
        if (reason == AwayReason.None || (reason == AwayReason.OutsideHours && policy.AnyHours)) return;

        // Patients are not told why: leave is the doctor's own business.
        throw new InvalidOperationException(policy.ForPatient
            ? "The doctor is not available at that time. Please choose another."
            : $"{AvailabilityService.Describe(reason)} Choose another time, or change the doctor's hours for that date.");
    }

    private async Task CheckOverlapAsync(Appointment appointment, SchedulingPolicy policy, CancellationToken cancellationToken)
    {
        var start = appointment.ScheduledAtUtc;
        var end = appointment.EndsAtUtc;
        var earliest = start.AddMinutes(-AppointmentTimes.LookBackMinutes);
        var nearby = await dbContext.Appointments
            .AsNoTracking()
            .Where(a => a.Id != appointment.Id
                     && (a.DoctorUserId == appointment.DoctorUserId || a.PatientId == appointment.PatientId)
                     && a.Status != AppointmentStatus.Cancelled && a.Status != AppointmentStatus.NoShow
                     && a.ScheduledAtUtc > earliest && a.ScheduledAtUtc < end)
            .Select(a => new { a.PatientId, a.ScheduledAtUtc, a.DurationMinutes })
            .ToListAsync(cancellationToken);

        var busy = nearby.Where(a => a.ScheduledAtUtc.AddMinutes(a.DurationMinutes) > start).OrderBy(a => a.ScheduledAtUtc).ToList();
        if (busy.FirstOrDefault(a => a.PatientId == appointment.PatientId) is { } own)
            throw new InvalidOperationException(policy.ForPatient
                ? "You already have an appointment at that time."
                : $"The patient already has an appointment {Describe(own.ScheduledAtUtc, own.DurationMinutes)}.");
        if (busy.Count > 0)
            throw new InvalidOperationException(policy.ForPatient
                ? "The doctor is not free at that time. Please choose another."
                : $"The doctor already has an appointment {Describe(busy[0].ScheduledAtUtc, busy[0].DurationMinutes)}.");
    }

    private string Describe(DateTime startUtc, int minutes) =>
        $"from {clock.ToLocal(startUtc).ToString(clock.TimeFormat)} to {clock.ToLocal(startUtc.AddMinutes(minutes)).ToString(clock.TimeFormat)} ({clock.ZoneName})";
}
