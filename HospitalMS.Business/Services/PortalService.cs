using HospitalMS.Business.Models;
using HospitalMS.Common.Constants;
using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace HospitalMS.Business.Services;

public sealed class PortalService(HospitalDbContext dbContext) : IPortalService
{
    /// <summary>How long before the start a patient may still cancel or move an appointment online.</summary>
    public static readonly TimeSpan ChangeNotice = TimeSpan.FromHours(2);
    public const int MaxDaysAhead = 180;

    private const int MaxReasonLength = 500;
    private const string CancelledByPatient = "Cancelled by the patient";

    public async Task<PortalProfileResponse?> GetProfileAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await dbContext.Users
            .AsNoTracking()
            .Include(u => u.LinkedPatient)
            .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);

        return user?.LinkedPatient is null ? null : ToProfileResponse(user.LinkedPatient);
    }

    public async Task<PortalProfileResponse?> UpdateProfileAsync(Guid userId, UpdatePortalProfileRequest request, CancellationToken cancellationToken = default)
    {
        var user = await dbContext.Users
            .Include(u => u.LinkedPatient)
            .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);

        if (user?.LinkedPatient is null) return null;

        var patient = user.LinkedPatient;
        patient.PhoneNumber = request.PhoneNumber;
        patient.Gender = request.Gender;
        patient.BloodGroup = request.BloodGroup;
        patient.AddressLine1 = request.AddressLine1;
        patient.City = request.City;
        patient.PostalCode = request.PostalCode;
        patient.Country = request.Country;
        patient.EmergencyContactName = request.EmergencyContactName;
        patient.EmergencyContactPhone = request.EmergencyContactPhone;
        patient.UpdatedAtUtc = DateTime.UtcNow;

        await dbContext.SaveChangesAsync(cancellationToken);
        return ToProfileResponse(patient);
    }

    public async Task<PortalDashboardResponse?> GetDashboardAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await dbContext.Users
            .AsNoTracking()
            .Include(u => u.LinkedPatient)
            .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);

        if (user?.LinkedPatient is null) return null;

        var patientId = user.LinkedPatient.Id;

        var upcomingAppointments = await dbContext.Appointments
            .AsNoTracking()
            .Include(a => a.DoctorUser)
            .Where(a => a.PatientId == patientId
                     && a.ScheduledAtUtc >= DateTime.UtcNow
                     && a.Status != AppointmentStatus.Cancelled
                     && a.Status != AppointmentStatus.NoShow)
            .OrderBy(a => a.ScheduledAtUtc)
            .Take(5)
            .Select(a => ToAppointmentResponse(a))
            .ToListAsync(cancellationToken);

        var activePrescriptions = await dbContext.Prescriptions
            .AsNoTracking()
            .Include(p => p.Medication)
            .Where(p => p.PatientId == patientId && p.Status == PrescriptionStatus.Active)
            .OrderByDescending(p => p.PrescribedAtUtc)
            .Take(5)
            .Select(p => ToPrescriptionResponse(p))
            .ToListAsync(cancellationToken);

        var totalEncounters = await dbContext.ClinicalEncounters
            .AsNoTracking()
            .CountAsync(e => e.PatientId == patientId, cancellationToken);

        return new PortalDashboardResponse(
            ToProfileResponse(user.LinkedPatient),
            upcomingAppointments,
            activePrescriptions,
            totalEncounters);
    }

    public async Task<IReadOnlyList<PortalAppointmentResponse>?> GetAppointmentsAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var patientId = await ResolvePatientIdAsync(userId, cancellationToken);
        if (patientId is null) return null;

        return await dbContext.Appointments
            .AsNoTracking()
            .Include(a => a.DoctorUser)
            .Where(a => a.PatientId == patientId.Value)
            .OrderByDescending(a => a.ScheduledAtUtc)
            .Select(a => ToAppointmentResponse(a))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<PortalDoctorResponse>> GetDoctorsAsync(CancellationToken cancellationToken = default)
    {
        var doctors = await dbContext.Users
            .AsNoTracking()
            .Where(u => u.IsActive && u.Role == UserRoles.Doctor)
            .ToListAsync(cancellationToken);

        return doctors
            .Select(u => new PortalDoctorResponse(u.Id, DisplayName(u), u.Specialization))
            .OrderBy(d => d.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public async Task<Guid?> BookAppointmentAsync(Guid userId, BookPortalAppointmentRequest request, CancellationToken cancellationToken = default)
    {
        var patientId = await ResolvePatientIdAsync(userId, cancellationToken);
        if (patientId is null) return null;

        CheckTime(request.ScheduledAtUtc);
        if (request.DurationMinutes is < 5 or > 120)
            throw new ArgumentException("Choose a duration between 5 and 120 minutes.");
        if (!AppointmentType.All.Contains(request.Type))
            throw new ArgumentException("Choose an appointment type from the list.");
        if (request.Reason?.Length > MaxReasonLength)
            throw new ArgumentException($"The reason can be at most {MaxReasonLength} characters long.");
        if (!await dbContext.Users.AnyAsync(
                u => u.Id == request.DoctorUserId && u.IsActive && u.Role == UserRoles.Doctor, cancellationToken))
            throw new ArgumentException("Choose a doctor from the list.");

        var appointment = new Appointment
        {
            PatientId = patientId.Value,
            DoctorUserId = request.DoctorUserId,
            ScheduledAtUtc = request.ScheduledAtUtc,
            DurationMinutes = request.DurationMinutes,
            Type = request.Type,
            Reason = request.Reason,
            Status = AppointmentStatus.Scheduled
        };
        dbContext.Appointments.Add(appointment);
        await SaveIfTimeIsFreeAsync(appointment, cancellationToken);
        return appointment.Id;
    }

    public async Task CancelAppointmentAsync(Guid userId, Guid appointmentId, string? reason, CancellationToken cancellationToken = default)
    {
        var appointment = await GetChangeableAsync(userId, appointmentId, cancellationToken);

        reason = reason?.Trim();
        if (reason?.Length > MaxReasonLength - CancelledByPatient.Length - 2)
            throw new ArgumentException("The reason is too long.");

        appointment.Status = AppointmentStatus.Cancelled;
        appointment.CancelledReason = string.IsNullOrEmpty(reason) ? CancelledByPatient : $"{CancelledByPatient}: {reason}";
        appointment.UpdatedAtUtc = DateTime.UtcNow;
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task RescheduleAppointmentAsync(
        Guid userId, Guid appointmentId, DateTime scheduledAtUtc, CancellationToken cancellationToken = default)
    {
        var appointment = await GetChangeableAsync(userId, appointmentId, cancellationToken);
        CheckTime(scheduledAtUtc);
        if (!await dbContext.Users.AnyAsync(u => u.Id == appointment.DoctorUserId && u.IsActive, cancellationToken))
            throw new InvalidOperationException("This doctor no longer takes appointments. Cancel this one and book another.");

        appointment.ScheduledAtUtc = scheduledAtUtc;
        appointment.Status = AppointmentStatus.Scheduled;
        appointment.UpdatedAtUtc = DateTime.UtcNow;
        await SaveIfTimeIsFreeAsync(appointment, cancellationToken);
    }

    private async Task<Appointment> GetChangeableAsync(Guid userId, Guid appointmentId, CancellationToken cancellationToken)
    {
        var patientId = await ResolvePatientIdAsync(userId, cancellationToken);
        var appointment = patientId is null ? null : await dbContext.Appointments
            .SingleOrDefaultAsync(a => a.Id == appointmentId && a.PatientId == patientId, cancellationToken);

        // The same answer for someone else's appointment as for none, so ids reveal nothing.
        if (appointment is null)
            throw new KeyNotFoundException($"Appointment '{appointmentId}' was not found.");
        if (!CanChange(appointment))
            throw new InvalidOperationException(
                $"This appointment can no longer be changed online. Changes close {ChangeNotice.TotalHours:0} hours before it starts; please call the hospital.");
        return appointment;
    }

    private static bool CanChange(Appointment a) =>
        a.Status is AppointmentStatus.Scheduled or AppointmentStatus.Confirmed
        && a.ScheduledAtUtc >= DateTime.UtcNow + ChangeNotice;

    private static void CheckTime(DateTime scheduledAtUtc)
    {
        if (scheduledAtUtc <= DateTime.UtcNow)
            throw new ArgumentException("Choose a date and time in the future.");
        if (scheduledAtUtc > DateTime.UtcNow.AddDays(MaxDaysAhead))
            throw new ArgumentException($"Choose a date within the next {MaxDaysAhead} days.");
    }

    /// <summary>
    /// Saves unless the doctor or the patient is busy. On PostgreSQL, portal bookings for one doctor (and for
    /// one patient) take turns, so two people cannot both find the same time free. Bookings by staff do not
    /// take part yet: Phase 4 of DEVELOPMENT_ROADMAP.md adds the rule to the database itself.
    /// </summary>
    private async Task SaveIfTimeIsFreeAsync(Appointment appointment, CancellationToken cancellationToken)
    {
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
        var earliest = start.AddDays(-1); // longer than any appointment
        var nearby = await dbContext.Appointments
            .AsNoTracking()
            .Where(a => a.Id != appointment.Id
                     && (a.DoctorUserId == appointment.DoctorUserId || a.PatientId == appointment.PatientId)
                     && a.Status != AppointmentStatus.Cancelled && a.Status != AppointmentStatus.NoShow
                     && a.ScheduledAtUtc > earliest && a.ScheduledAtUtc < end)
            .Select(a => new { a.PatientId, a.ScheduledAtUtc, a.DurationMinutes })
            .ToListAsync(cancellationToken);

        var busy = nearby.Where(a => a.ScheduledAtUtc.AddMinutes(a.DurationMinutes) > start).ToList();
        if (busy.Any(a => a.PatientId == appointment.PatientId))
            throw new InvalidOperationException("You already have an appointment at that time.");
        if (busy.Count > 0)
            throw new InvalidOperationException("The doctor is not free at that time. Please choose another.");

        await dbContext.SaveChangesAsync(cancellationToken);
        if (transaction is not null) await transaction.CommitAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<PortalEncounterResponse>?> GetEncountersAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var patientId = await ResolvePatientIdAsync(userId, cancellationToken);
        if (patientId is null) return null;

        return await dbContext.ClinicalEncounters
            .AsNoTracking()
            .Include(e => e.AttendingDoctor)
            .Where(e => e.PatientId == patientId.Value)
            .OrderByDescending(e => e.StartedAtUtc)
            .Select(e => ToEncounterResponse(e))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<PortalPrescriptionResponse>?> GetPrescriptionsAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var patientId = await ResolvePatientIdAsync(userId, cancellationToken);
        if (patientId is null) return null;

        return await dbContext.Prescriptions
            .AsNoTracking()
            .Include(p => p.Medication)
            .Where(p => p.PatientId == patientId.Value)
            .OrderByDescending(p => p.PrescribedAtUtc)
            .Select(p => ToPrescriptionResponse(p))
            .ToListAsync(cancellationToken);
    }

    public async Task LogSessionAsync(Guid userId, LogPortalSessionRequest request, CancellationToken cancellationToken = default)
    {
        var patientId = await ResolvePatientIdAsync(userId, cancellationToken);
        if (patientId is null) return;

        dbContext.PatientPortalSessions.Add(new PatientPortalSession
        {
            UserId = userId,
            PatientId = patientId.Value,
            IpAddress = Truncate(request.IpAddress, 50),
            UserAgent = Truncate(request.UserAgent, 500)
        });
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private static string? Truncate(string? value, int maxLength) => value?.Length > maxLength ? value[..maxLength] : value;

    private static string DisplayName(User user) =>
        $"{user.FirstName} {user.LastName}".Trim() is { Length: > 0 } fullName ? fullName : user.Username;

    private async Task<Guid?> ResolvePatientIdAsync(Guid userId, CancellationToken cancellationToken)
    {
        var linkedPatientId = await dbContext.Users
            .AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => u.LinkedPatientId)
            .FirstOrDefaultAsync(cancellationToken);
        return linkedPatientId;
    }

    private static PortalProfileResponse ToProfileResponse(Data.Persistence.Entities.Patient p) => new(
        p.Id, p.FirstName, p.LastName, p.MedicalRecordNumber, p.DateOfBirth,
        p.Email, p.PhoneNumber, p.Gender, p.BloodGroup,
        p.AddressLine1, p.City, p.PostalCode, p.Country,
        p.EmergencyContactName, p.EmergencyContactPhone);

    private static PortalAppointmentResponse ToAppointmentResponse(Appointment a) => new(
        a.Id, a.ScheduledAtUtc, a.DurationMinutes, a.Status, a.Type,
        a.Reason, DisplayName(a.DoctorUser), CanChange(a));

    private static PortalEncounterResponse ToEncounterResponse(ClinicalEncounter e) => new(
        e.Id, e.StartedAtUtc, e.EndedAtUtc, e.EncounterType,
        e.ChiefComplaint, e.Assessment, e.Plan, e.FollowUpNotes,
        e.IsClosed, DisplayName(e.AttendingDoctor));

    private static PortalPrescriptionResponse ToPrescriptionResponse(Prescription p) => new(
        p.Id, p.Medication.GenericName, p.Medication.BrandName, p.Medication.Form,
        p.Medication.Strength, p.Medication.RouteOfAdministration,
        p.Dose, p.Frequency, p.DurationDays, p.Instructions,
        p.Status, p.Medication.IsControlled, p.PrescribedAtUtc, p.DispensedAtUtc);
}
