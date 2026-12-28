using HospitalMS.Business.Models;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Time;
using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace HospitalMS.Business.Services;

public sealed class EncounterService(HospitalDbContext dbContext, HospitalClock clock, ICurrentUser currentUser) : IEncounterService
{
    public async Task<IReadOnlyList<EncounterResponse>> GetAllAsync(
        Guid? patientId = null,
        bool? isClosed = null,
        Guid? attendingDoctorId = null,
        Guid? appointmentId = null,
        CancellationToken cancellationToken = default)
    {
        var query = Detailed();

        if (patientId.HasValue)
            query = query.Where(e => e.PatientId == patientId.Value);
        if (isClosed.HasValue)
            query = query.Where(e => e.IsClosed == isClosed.Value);
        if (attendingDoctorId.HasValue)
            query = query.Where(e => e.AttendingDoctorId == attendingDoctorId.Value);
        if (appointmentId.HasValue)
            query = query.Where(e => e.AppointmentId == appointmentId.Value);

        var encounters = await query
            .OrderByDescending(e => e.StartedAtUtc)
            .ToListAsync(cancellationToken);

        return encounters.Select(ToResponse).ToArray();
    }

    private IQueryable<ClinicalEncounter> Detailed() => dbContext.ClinicalEncounters.AsNoTracking()
            .Include(e => e.Patient)
            .Include(e => e.AttendingDoctor)
            .Include(e => e.Diagnoses)
            .Include(e => e.VitalSigns).ThenInclude(v => v.RecordedByUser);

    public async Task<PagedResult<EncounterResponse>> SearchAsync(ListQuery list, Guid? doctorId = null, CancellationToken cancellationToken = default)
    {
        var query = Detailed();
        if (doctorId is { } doctor) query = query.Where(x => x.AttendingDoctorId == doctor);
        if (list.PatientId is { } patientId) query = query.Where(x => x.PatientId == patientId);
        if (list.Status is EncounterState.Open or EncounterState.Closed)
            query = query.Where(x => x.IsClosed == (list.Status == EncounterState.Closed));
        foreach (var word in Paging.Words(list.Text))
            query = query.Where(x =>
                x.Patient.FirstName.ToLower().Contains(word) || x.Patient.LastName.ToLower().Contains(word)
                || x.Patient.MedicalRecordNumber.ToLower().Contains(word)
                || (x.ChiefComplaint != null && x.ChiefComplaint.ToLower().Contains(word)));

        var sorted = list.Sort switch
        {
            "patient" => query.By(x => x.Patient.LastName, list.Desc).Then(x => x.Patient.FirstName, list.Desc),
            "doctor" => query.By(x => x.AttendingDoctor.LastName, list.Desc).Then(x => x.AttendingDoctor.FirstName, list.Desc),
            "type" => query.By(x => x.EncounterType, list.Desc),
            "status" => query.By(x => x.IsClosed, list.Desc),
            "started" => query.By(x => x.StartedAtUtc, list.Desc),
            _ => query.OrderByDescending(x => x.StartedAtUtc)
        };
        return await sorted.ToPageAsync(list.Page, list.PageSize, ToResponse, cancellationToken);
    }

    public Task<int> CountPatientsSeenAsync(Guid doctorId, CancellationToken cancellationToken = default) =>
        dbContext.ClinicalEncounters.Where(e => e.AttendingDoctorId == doctorId).Select(e => e.PatientId).Distinct().CountAsync(cancellationToken);

    public async Task<IReadOnlyList<EncounterChoice>> GetChoicesAsync(Guid patientId, CancellationToken cancellationToken = default)
    {
        var encounters = await dbContext.ClinicalEncounters
            .AsNoTracking()
            .Where(e => e.PatientId == patientId)
            .OrderBy(e => e.IsClosed).ThenByDescending(e => e.StartedAtUtc)
            .Select(e => new
            {
                e.Id, e.StartedAtUtc, e.EncounterType, e.IsClosed,
                e.AttendingDoctor.FirstName, e.AttendingDoctor.LastName, e.AttendingDoctor.Username
            })
            .ToListAsync(cancellationToken);

        return encounters
            .Select(e =>
            {
                var fullName = $"{e.FirstName} {e.LastName}".Trim();
                return new EncounterChoice(e.Id, e.StartedAtUtc, e.EncounterType, fullName.Length > 0 ? fullName : e.Username, e.IsClosed);
            })
            .ToArray();
    }

    public async Task<EncounterResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var encounter = await dbContext.ClinicalEncounters
            .AsNoTracking()
            .Include(e => e.Patient)
            .Include(e => e.AttendingDoctor)
            .Include(e => e.Diagnoses)
            .Include(e => e.VitalSigns).ThenInclude(v => v.RecordedByUser)
            .FirstOrDefaultAsync(e => e.Id == id, cancellationToken);

        return encounter is null ? null : ToResponse(encounter);
    }

    public async Task<EncounterResponse> CreateAsync(CreateEncounterRequest request, CancellationToken cancellationToken = default)
    {
        await using var transaction = request.AppointmentId is { } visitId
            ? await dbContext.BeginLockedAsync([AppointmentService.VisitKey(visitId)], cancellationToken)
            : null;
        if (request.AppointmentId is { } appointmentId)
            await CheckAppointmentAsync(appointmentId, request.PatientId, cancellationToken);

        var encounter = new ClinicalEncounter
        {
            PatientId = request.PatientId,
            AppointmentId = request.AppointmentId,
            AttendingDoctorId = request.AttendingDoctorId,
            EncounterType = request.EncounterType,
            ChiefComplaint = request.ChiefComplaint,
            HistoryOfPresentIllness = request.HistoryOfPresentIllness,
            Examination = request.Examination,
            Assessment = request.Assessment,
            Plan = request.Plan
        };

        dbContext.ClinicalEncounters.Add(encounter);
        await dbContext.SaveChangesAsync(cancellationToken);
        if (transaction is not null) await transaction.CommitAsync(cancellationToken);

        return await GetByIdAsync(encounter.Id, cancellationToken)
            ?? throw new InvalidOperationException("Encounter was not found after creation.");
    }

    private async Task CheckAppointmentAsync(Guid appointmentId, Guid patientId, CancellationToken cancellationToken)
    {
        var appointment = await dbContext.Appointments.AsNoTracking()
            .Where(a => a.Id == appointmentId).Select(a => new { a.PatientId, a.Status }).SingleOrDefaultAsync(cancellationToken)
            ?? throw new KeyNotFoundException($"Appointment '{appointmentId}' was not found.");
        if (appointment.PatientId != patientId)
            throw new ArgumentException("The appointment belongs to another patient.");
        CheckTakesPlace(appointment.Status);
        if (await dbContext.ClinicalEncounters.AnyAsync(e => e.AppointmentId == appointmentId && !e.IsClosed, cancellationToken))
            throw new InvalidOperationException("This appointment already has an open encounter. Use that one.");
    }

    private static void CheckTakesPlace(string status)
    {
        if (status is AppointmentStatus.Cancelled or AppointmentStatus.NoShow)
            throw new InvalidOperationException("This appointment was cancelled or missed, so nothing can be ordered for it.");
    }

    internal static ClinicalEncounter NewFor(Appointment appointment) => new()
    {
        PatientId = appointment.PatientId,
        AppointmentId = appointment.Id,
        AttendingDoctorId = appointment.DoctorUserId,
        EncounterType = EncounterType.Outpatient,
        ChiefComplaint = appointment.Reason
    };

    public async Task<EncounterResponse> OpenForAppointmentAsync(Guid appointmentId, CancellationToken cancellationToken = default)
    {
        await using var transaction = await dbContext.BeginLockedAsync([AppointmentService.VisitKey(appointmentId)], cancellationToken);
        var appointment = await dbContext.Appointments.FindAsync([appointmentId], cancellationToken)
            ?? throw new KeyNotFoundException($"Appointment '{appointmentId}' was not found.");
        CheckTakesPlace(appointment.Status);

        var openId = await dbContext.ClinicalEncounters
            .Where(e => e.AppointmentId == appointmentId && !e.IsClosed)
            .Select(e => (Guid?)e.Id).FirstOrDefaultAsync(cancellationToken);
        if (openId is null)
        {
            var encounter = NewFor(appointment);
            dbContext.ClinicalEncounters.Add(encounter);
            openId = encounter.Id;

            // The patient is here and the doctor begins, so the visit leaves the waiting queue.
            if (appointment.Status is AppointmentStatus.CheckedIn or AppointmentStatus.WaitingForDoctor
                && AppointmentLifecycle.Allows(appointment.Status, AppointmentStatus.InProgress, currentUser.Role))
                dbContext.ChangeStatus(appointment, AppointmentStatus.InProgress, currentUser, null, clock);

            await dbContext.SaveChangesAsync(cancellationToken);
            if (transaction is not null) await transaction.CommitAsync(cancellationToken);
        }

        return await GetByIdAsync(openId.Value, cancellationToken)
            ?? throw new InvalidOperationException("Encounter was not found after creation.");
    }

    public async Task<EncounterResponse> UpdateAsync(Guid id, UpdateEncounterRequest request, CancellationToken cancellationToken = default)
    {
        var encounter = await dbContext.ClinicalEncounters.FindAsync([id], cancellationToken)
            ?? throw new KeyNotFoundException($"Encounter '{id}' was not found.");

        if (encounter.IsClosed)
            throw new InvalidOperationException("Cannot update a closed encounter.");
        if (request.EncounterType != EncounterType.Inpatient && await dbContext.Admissions.AnyAsync(a => a.EncounterId == id, cancellationToken))
            throw new InvalidOperationException("This encounter belongs to a stay in the hospital, so its type stays Inpatient.");

        encounter.EncounterType = request.EncounterType;
        encounter.ChiefComplaint = request.ChiefComplaint;
        encounter.HistoryOfPresentIllness = request.HistoryOfPresentIllness;
        encounter.Examination = request.Examination;
        encounter.Assessment = request.Assessment;
        encounter.Plan = request.Plan;
        encounter.FollowUpNotes = request.FollowUpNotes;
        encounter.UpdatedAtUtc = DateTime.UtcNow;

        await dbContext.SaveChangesAsync(cancellationToken);

        return await GetByIdAsync(id, cancellationToken)
            ?? throw new InvalidOperationException("Encounter was not found after update.");
    }

    public async Task<EncounterResponse> CloseAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var visitId = await dbContext.ClinicalEncounters.Where(e => e.Id == id).Select(e => e.AppointmentId).SingleOrDefaultAsync(cancellationToken);
        await using var transaction = await dbContext.BeginLockedAsync(
            [visitId is null ? $"encounter:{id}" : AppointmentService.VisitKey(visitId.Value)], cancellationToken);
        var encounter = await dbContext.ClinicalEncounters.FindAsync([id], cancellationToken)
            ?? throw new KeyNotFoundException($"Encounter '{id}' was not found.");

        if (encounter.IsClosed)
            throw new InvalidOperationException("Encounter is already closed.");
        if (await dbContext.Admissions.AnyAsync(a => a.EncounterId == id, cancellationToken))
            throw new InvalidOperationException("This encounter belongs to a stay in the hospital and closes when the patient leaves.");

        encounter.IsClosed = true;
        encounter.EndedAtUtc = DateTime.UtcNow;
        encounter.UpdatedAtUtc = DateTime.UtcNow;

        // The visit is over once its encounter is closed. A cancelled or missed appointment stays as it is.
        var appointment = encounter.AppointmentId is { } appointmentId
            ? await dbContext.Appointments.FindAsync([appointmentId], cancellationToken) : null;
        if (appointment is not null && !AppointmentStatus.IsFinal(appointment.Status))
            dbContext.RecordStatus(appointment, AppointmentStatus.Completed, currentUser, "The encounter was closed", clock.UtcNow);
        if (appointment?.Status is null or AppointmentStatus.Completed)
            await dbContext.ChargeConsultationAsync(encounter, currentUser.Id, cancellationToken);

        await dbContext.SaveChangesAsync(cancellationToken);
        if (transaction is not null) await transaction.CommitAsync(cancellationToken);

        return await GetByIdAsync(id, cancellationToken)
            ?? throw new InvalidOperationException("Encounter was not found after close.");
    }

    public async Task<DiagnosisResponse> AddDiagnosisAsync(Guid encounterId, AddDiagnosisRequest request, CancellationToken cancellationToken = default)
    {
        var encounter = await dbContext.ClinicalEncounters.FindAsync([encounterId], cancellationToken)
            ?? throw new KeyNotFoundException($"Encounter '{encounterId}' was not found.");

        if (encounter.IsClosed)
            throw new InvalidOperationException("Cannot add a diagnosis to a closed encounter.");

        var diagnosis = new Diagnosis
        {
            EncounterId = encounterId,
            IcdCode = request.IcdCode,
            Description = request.Description,
            DiagnosisType = request.DiagnosisType
        };

        dbContext.Diagnoses.Add(diagnosis);
        await dbContext.SaveChangesAsync(cancellationToken);

        return ToDiagnosisResponse(diagnosis);
    }

    public async Task DeleteDiagnosisAsync(Guid encounterId, Guid diagnosisId, CancellationToken cancellationToken = default)
    {
        var diagnosis = await dbContext.Diagnoses
            .FirstOrDefaultAsync(d => d.Id == diagnosisId && d.EncounterId == encounterId, cancellationToken)
            ?? throw new KeyNotFoundException($"Diagnosis '{diagnosisId}' was not found on encounter '{encounterId}'.");

        dbContext.Diagnoses.Remove(diagnosis);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<VitalsResponse> AddVitalsAsync(Guid encounterId, Guid recordedByUserId, AddVitalsRequest request, CancellationToken cancellationToken = default)
    {
        var encounter = await dbContext.ClinicalEncounters.FindAsync([encounterId], cancellationToken)
            ?? throw new KeyNotFoundException($"Encounter '{encounterId}' was not found.");

        if (encounter.IsClosed)
            throw new InvalidOperationException("Cannot add vitals to a closed encounter.");

        var vitals = new VitalSigns
        {
            EncounterId = encounterId,
            RecordedByUserId = recordedByUserId,
            HeightCm = request.HeightCm,
            WeightKg = request.WeightKg,
            TemperatureCelsius = request.TemperatureCelsius,
            BloodPressureSystolic = request.BloodPressureSystolic,
            BloodPressureDiastolic = request.BloodPressureDiastolic,
            HeartRateBpm = request.HeartRateBpm,
            RespiratoryRate = request.RespiratoryRate,
            OxygenSaturationPct = request.OxygenSaturationPct,
            Notes = request.Notes
        };

        dbContext.VitalSigns.Add(vitals);
        await dbContext.SaveChangesAsync(cancellationToken);

        var user = await dbContext.Users.FindAsync([recordedByUserId], cancellationToken);
        vitals.RecordedByUser = user!;

        return ToVitalsResponse(vitals);
    }

    private static EncounterResponse ToResponse(ClinicalEncounter e) => new(
        e.Id,
        e.PatientId,
        $"{e.Patient.FirstName} {e.Patient.LastName}",
        e.Patient.MedicalRecordNumber,
        e.AppointmentId,
        e.AttendingDoctorId,
        PersonName.Of(e.AttendingDoctor),
        e.EncounterType,
        e.StartedAtUtc,
        e.EndedAtUtc,
        e.ChiefComplaint,
        e.HistoryOfPresentIllness,
        e.Examination,
        e.Assessment,
        e.Plan,
        e.FollowUpNotes,
        e.IsClosed,
        e.CreatedAtUtc,
        e.UpdatedAtUtc,
        e.Diagnoses.OrderBy(d => d.CreatedAtUtc).Select(ToDiagnosisResponse).ToArray(),
        e.VitalSigns.OrderByDescending(v => v.RecordedAtUtc).Select(ToVitalsResponse).ToArray(),
        e.Patient.DateOfBirth);

    private static DiagnosisResponse ToDiagnosisResponse(Diagnosis d) => new(
        d.Id,
        d.EncounterId,
        d.IcdCode,
        d.Description,
        d.DiagnosisType,
        d.CreatedAtUtc);

    private static VitalsResponse ToVitalsResponse(VitalSigns v) => new(
        v.Id,
        v.EncounterId,
        v.RecordedByUserId,
        v.RecordedByUser is null ? string.Empty : PersonName.Of(v.RecordedByUser),
        v.RecordedAtUtc,
        v.HeightCm,
        v.WeightKg,
        v.TemperatureCelsius,
        v.BloodPressureSystolic,
        v.BloodPressureDiastolic,
        v.HeartRateBpm,
        v.RespiratoryRate,
        v.OxygenSaturationPct,
        v.Notes);
}
