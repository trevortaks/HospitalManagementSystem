using HospitalMS.Common.Constants;
using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace HospitalMS.Business.Services;

public sealed class AppointmentBooking(HospitalDbContext dbContext, IDoctorScheduleService schedules) : IAppointmentBooking
{
    public const int MinMinutes = 5;
    public const int MaxMinutes = 480;
    public const int MaxDaysAhead = 730;

    /// <summary>A patient who walks in is written down a little after the visit started.</summary>
    public static readonly TimeSpan LateEntry = TimeSpan.FromMinutes(15);

    private const int MaxReasonLength = 500;
    private const int MaxNotesLength = 2000;
    private const string ExclusionViolation = "23P01"; // PostgreSQL error code

    /// <summary>The API's times are UTC, with or without the Z; a time with another offset is converted.</summary>
    public static DateTime AsUtc(DateTime value) =>
        value.Kind == DateTimeKind.Local ? value.ToUniversalTime() : DateTime.SpecifyKind(value, DateTimeKind.Utc);

    /// <summary>
    /// Appointments that take up time. EX_Appointments_DoctorTime and EX_Appointments_PatientTime in the database
    /// use the same condition; change them together.
    /// </summary>
    internal static IQueryable<Appointment> Open(HospitalDbContext dbContext) => dbContext.Appointments
        .AsNoTracking()
        .Where(a => a.Status != AppointmentStatus.Completed && a.Status != AppointmentStatus.Cancelled && a.Status != AppointmentStatus.NoShow);

    public static void CheckDuration(int minutes)
    {
        if (minutes is < MinMinutes or > MaxMinutes)
            throw new ArgumentException("An appointment must last between 5 minutes and 8 hours.");
    }

    public static void CheckDetails(string type, string? reason, string? notes)
    {
        if (!AppointmentType.All.Contains(type))
            throw new ArgumentException("Choose an appointment type from the list.");
        if (reason?.Length > MaxReasonLength)
            throw new ArgumentException($"The reason can be at most {MaxReasonLength} characters long.");
        if (notes?.Length > MaxNotesLength)
            throw new ArgumentException($"The notes can be at most {MaxNotesLength} characters long.");
    }

    public async Task CheckAsync(Appointment appointment, CancellationToken cancellationToken = default)
    {
        CheckDetails(appointment.Type, appointment.Reason, appointment.Notes);
        CheckDuration(appointment.DurationMinutes);
        if (appointment.ScheduledAtUtc < DateTime.UtcNow - LateEntry)
            throw new ArgumentException("Choose a date and time in the future.");
        if (appointment.ScheduledAtUtc > DateTime.UtcNow.AddDays(MaxDaysAhead))
            throw new ArgumentException("Choose a date within the next two years.");
        if (!await dbContext.Users.AnyAsync(
                u => u.Id == appointment.DoctorUserId && u.IsActive && u.Role == UserRoles.Doctor, cancellationToken))
            throw new ArgumentException("Choose a doctor from the list.");
        if (!await dbContext.Patients.AnyAsync(p => p.Id == appointment.PatientId, cancellationToken))
            throw new ArgumentException("Choose a patient from the list.");
    }

    public async Task SaveAsync(
        Appointment appointment, bool byPatient = false, bool checkSchedule = true, CancellationToken cancellationToken = default)
    {
        // On PostgreSQL, bookings for one doctor (and for one patient) take turns, so two people cannot both find
        // the same time free. The exclusion constraints on the table are the safety net behind this.
        await using var transaction = dbContext.Database.IsRelational()
            ? await dbContext.Database.BeginTransactionAsync(cancellationToken)
            : null;
        if (transaction is not null)
        {
            // Always in the same order, so that two bookings cannot wait for each other.
            foreach (var key in new[] { appointment.DoctorUserId.ToString(), appointment.PatientId.ToString() }.Order(StringComparer.Ordinal))
                await dbContext.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))", cancellationToken);
        }

        var start = appointment.ScheduledAtUtc;
        var end = start.AddMinutes(appointment.DurationMinutes);
        if (checkSchedule)
        {
            // Only staff can decide that a visit is an emergency.
            var emergency = !byPatient && appointment.Type == AppointmentType.Emergency;
            if (await schedules.FindProblemAsync(appointment.DoctorUserId, start, end, emergency, cancellationToken) is { } problem)
                throw new InvalidOperationException(problem);
        }

        var earliest = start.AddDays(-1); // longer than any appointment
        var nearby = await Open(dbContext)
            .Where(a => a.Id != appointment.Id
                     && (a.DoctorUserId == appointment.DoctorUserId || a.PatientId == appointment.PatientId)
                     && a.ScheduledAtUtc > earliest && a.ScheduledAtUtc < end)
            .Select(a => new { a.PatientId, a.ScheduledAtUtc, a.DurationMinutes })
            .ToListAsync(cancellationToken);

        var busy = nearby.Where(a => a.ScheduledAtUtc.AddMinutes(a.DurationMinutes) > start).ToList();
        if (busy.Any(a => a.PatientId == appointment.PatientId))
            throw new InvalidOperationException(byPatient
                ? "You already have an appointment at that time."
                : "The patient already has an appointment at that time.");
        if (busy.Count > 0)
            throw new InvalidOperationException("The doctor is not free at that time. Please choose another.");

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is System.Data.Common.DbException { SqlState: ExclusionViolation })
        {
            throw new InvalidOperationException("That time was just taken. Please choose another.");
        }
        if (transaction is not null) await transaction.CommitAsync(cancellationToken);
    }
}
