using HospitalMS.Business.Models;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Constants;
using HospitalMS.Common.Time;
using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace HospitalMS.Business.Services;

public sealed class PortalService(
    HospitalDbContext dbContext, IAppointmentScheduler scheduler, IAvailabilityService availability,
    HospitalClock clock, AppointmentPolicy rules, ICurrentUser currentUser) : IPortalService
{
    private const int MaxReasonLength = AppointmentScheduler.MaxReasonLength;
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

        var now = clock.UtcNow;
        var upcomingAppointments = await dbContext.Appointments
            .AsNoTracking()
            .Include(a => a.DoctorUser)
            .Where(a => a.PatientId == patientId
                     && a.ScheduledAtUtc >= now
                     && a.Status != AppointmentStatus.Cancelled
                     && a.Status != AppointmentStatus.NoShow)
            .OrderBy(a => a.ScheduledAtUtc)
            .Take(5)
            .Select(a => ToAppointmentResponse(a, now, rules))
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

        var now = clock.UtcNow;
        return await dbContext.Appointments
            .AsNoTracking()
            .Include(a => a.DoctorUser)
            .Where(a => a.PatientId == patientId.Value)
            .OrderByDescending(a => a.ScheduledAtUtc)
            .Select(a => ToAppointmentResponse(a, now, rules))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<PortalDoctorResponse>> GetDoctorsAsync(CancellationToken cancellationToken = default)
    {
        var doctors = await dbContext.Users
            .AsNoTracking()
            .Where(u => u.IsActive && u.Role == UserRoles.Doctor)
            .ToListAsync(cancellationToken);

        return doctors
            .Select(u => new PortalDoctorResponse(u.Id, PersonName.Of(u), u.Specialization))
            .OrderBy(d => d.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public async Task<Guid?> BookAppointmentAsync(Guid userId, BookPortalAppointmentRequest request, CancellationToken cancellationToken = default)
    {
        var patientId = await ResolvePatientIdAsync(userId, cancellationToken);
        if (patientId is null) return null;

        var appointment = new Appointment
        {
            PatientId = patientId.Value,
            DoctorUserId = request.DoctorUserId,
            ScheduledAtUtc = request.ScheduledAtUtc,
            DurationMinutes = request.DurationMinutes ?? rules.DurationMinutes,
            Type = request.Type,
            Reason = request.Reason
        };
        dbContext.RecordStatus(appointment, AppointmentStatus.Scheduled, currentUser, null, clock.UtcNow);
        dbContext.Appointments.Add(appointment);
        await scheduler.SaveAsync(appointment, SchedulingPolicy.ForPatients(rules), TellAsync(appointment, NotificationKind.AppointmentBooked), cancellationToken);
        return appointment.Id;
    }

    public async Task CancelAppointmentAsync(Guid userId, Guid appointmentId, string? reason, CancellationToken cancellationToken = default)
    {
        var appointment = await GetChangeableAsync(userId, appointmentId, rules.CancellationNoticeHours, cancellationToken);

        reason = reason?.Trim();
        if (reason?.Length > MaxReasonLength - CancelledByPatient.Length - 2)
            throw new ArgumentException("The reason is too long.");

        appointment.CancelledReason = string.IsNullOrEmpty(reason) ? CancelledByPatient : $"{CancelledByPatient}: {reason}";
        dbContext.RecordStatus(appointment, AppointmentStatus.Cancelled, currentUser, appointment.CancelledReason, clock.UtcNow);
        await TellAsync(appointment, NotificationKind.AppointmentCancelled)(cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task RescheduleAppointmentAsync(
        Guid userId, Guid appointmentId, DateTime scheduledAtUtc, CancellationToken cancellationToken = default)
    {
        var appointment = await GetChangeableAsync(userId, appointmentId, rules.RescheduleNoticeHours, cancellationToken);

        scheduledAtUtc = AppointmentScheduler.AsUtc(scheduledAtUtc);
        var before = appointment.ScheduledAtUtc;
        appointment.ScheduledAtUtc = scheduledAtUtc;
        dbContext.RecordStatus(
            appointment, AppointmentStatus.Scheduled, currentUser,
            $"By the patient: {AppointmentService.DescribeMove(before, scheduledAtUtc, clock)}", clock.UtcNow);
        await scheduler.SaveAsync(appointment, SchedulingPolicy.ForPatients(rules), TellAsync(appointment, NotificationKind.AppointmentMoved), cancellationToken);
    }

    private Func<CancellationToken, Task> TellAsync(Appointment appointment, string kind) =>
        ct => dbContext.TellAboutAppointmentAsync(appointment, kind, currentUser.Id, clock, ct);

    public async Task<AvailableDay?> GetAvailableTimesAsync(
        Guid userId, Guid doctorUserId, DateOnly date, int? durationMinutes, Guid? exceptAppointmentId, CancellationToken cancellationToken = default)
    {
        var query = await ToQueryAsync(userId, doctorUserId, durationMinutes, exceptAppointmentId, cancellationToken);
        return query is null ? null : await availability.GetDayAsync(query, date, SchedulingPolicy.ForPatients(rules), cancellationToken);
    }

    public async Task<IReadOnlyList<AvailableDaySummary>?> GetAvailableDaysAsync(
        Guid userId, Guid doctorUserId, DateOnly from, int days, int? durationMinutes, Guid? exceptAppointmentId, CancellationToken cancellationToken = default)
    {
        var query = await ToQueryAsync(userId, doctorUserId, durationMinutes, exceptAppointmentId, cancellationToken);
        return query is null ? null : await availability.GetDaysAsync(query, from, days, SchedulingPolicy.ForPatients(rules), cancellationToken);
    }

    private async Task<AvailabilityQuery?> ToQueryAsync(
        Guid userId, Guid doctorUserId, int? durationMinutes, Guid? exceptAppointmentId, CancellationToken cancellationToken)
    {
        if (await ResolvePatientIdAsync(userId, cancellationToken) is not { } patientId) return null;

        // Leaving out someone else's appointment would show when it is, so only the patient's own counts.
        if (exceptAppointmentId is { } id && !await dbContext.Appointments.AnyAsync(a => a.Id == id && a.PatientId == patientId, cancellationToken))
            throw new KeyNotFoundException($"Appointment '{id}' was not found.");
        return new AvailabilityQuery(doctorUserId, durationMinutes, patientId, exceptAppointmentId);
    }

    private async Task<Appointment> GetChangeableAsync(
        Guid userId, Guid appointmentId, int noticeHours, CancellationToken cancellationToken)
    {
        var patientId = await ResolvePatientIdAsync(userId, cancellationToken);
        var appointment = patientId is null ? null : await dbContext.Appointments
            .SingleOrDefaultAsync(a => a.Id == appointmentId && a.PatientId == patientId, cancellationToken);

        // The same answer for someone else's appointment as for none, so ids reveal nothing.
        if (appointment is null)
            throw new KeyNotFoundException($"Appointment '{appointmentId}' was not found.");
        if (!CanChange(appointment, clock.UtcNow, noticeHours))
            throw new InvalidOperationException("This appointment can no longer be changed online. "
                + (noticeHours == 0 ? "" : $"Changes close {noticeHours} hour{(noticeHours == 1 ? "" : "s")} before it starts; ") + "please call the hospital.");
        return appointment;
    }

    private static bool CanChange(Appointment a, DateTime nowUtc, int noticeHours) =>
        a.Status is AppointmentStatus.Scheduled or AppointmentStatus.Confirmed
        && a.ScheduledAtUtc >= nowUtc.AddHours(noticeHours);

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

    private static PortalAppointmentResponse ToAppointmentResponse(Appointment a, DateTime nowUtc, AppointmentPolicy rules) => new(
        a.Id, a.ScheduledAtUtc, a.DurationMinutes, a.Status, a.Type,
        a.Reason, PersonName.Of(a.DoctorUser), 
        CanChange(a, nowUtc, rules.RescheduleNoticeHours), CanChange(a, nowUtc, rules.CancellationNoticeHours), a.DoctorUserId);

    private static PortalEncounterResponse ToEncounterResponse(ClinicalEncounter e) => new(
        e.Id, e.StartedAtUtc, e.EndedAtUtc, e.EncounterType,
        e.ChiefComplaint, e.Assessment, e.Plan, e.FollowUpNotes,
        e.IsClosed, PersonName.Of(e.AttendingDoctor));

    private static PortalPrescriptionResponse ToPrescriptionResponse(Prescription p) => new(
        p.Id, p.Medication.GenericName, p.Medication.BrandName, p.Medication.Form,
        p.Medication.Strength, p.Medication.RouteOfAdministration,
        p.Dose, p.Frequency, p.DurationDays, p.Instructions,
        p.Status, p.Medication.IsControlled, p.PrescribedAtUtc, p.DispensedAtUtc);
}
