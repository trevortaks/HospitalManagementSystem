using HospitalMS.Business.Models;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Constants;
using HospitalMS.Common.Time;
using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace HospitalMS.Business.Services;

/// <summary>The stay of a patient, from admission to leaving. Beds themselves are the work of <see cref="IBedManagementService"/>.</summary>
public interface IAdmissionService
{
    /// <summary>Everyone who has a bed now.</summary>
    Task<IReadOnlyList<InpatientRow>> GetCurrentAsync(Guid? wardId = null, Guid? doctorUserId = null, CancellationToken cancellationToken = default);
    /// <summary>Earlier stays, the last to leave first.</summary>
    Task<PagedResult<InpatientRow>> GetPastAsync(string? text, int page, CancellationToken cancellationToken = default);
    Task<AdmissionResponse?> GetAsync(Guid id, CancellationToken cancellationToken = default);
    Task<Guid?> FindByEncounterAsync(Guid encounterId, CancellationToken cancellationToken = default);
    Task<Guid> AdmitAsync(AdmitPatientRequest request, CancellationToken cancellationToken = default);
    Task<Guid> RegisterAsync(Guid allocationId, RegisterStayRequest request, CancellationToken cancellationToken = default);
    Task TransferAsync(Guid id, TransferPatientRequest request, CancellationToken cancellationToken = default);
    /// <summary>A doctor's note is a ward round, a nurse's note a nursing note.</summary>
    Task AddNoteAsync(Guid id, AddAdmissionNoteRequest request, CancellationToken cancellationToken = default);
    Task SaveSummaryAsync(Guid id, DischargeSummaryRequest request, CancellationToken cancellationToken = default);
    Task WithdrawApprovalAsync(Guid id, CancellationToken cancellationToken = default);
    /// <summary>The patient has left: frees the bed, ends the medication, closes the encounter and charges the rest.</summary>
    Task RecordLeftAsync(Guid id, CancellationToken cancellationToken = default);
}

public sealed class AdmissionService(
    HospitalDbContext dbContext, IBedManagementService beds, HospitalClock clock, ICurrentUser currentUser) : IAdmissionService
{
    private const int PageSize = 25;
    private const int MaxNotes = 500;

    public async Task<IReadOnlyList<InpatientRow>> GetCurrentAsync(Guid? wardId = null, Guid? doctorUserId = null, CancellationToken cancellationToken = default)
    {
        var query = dbContext.BedAllocations.AsNoTracking().Where(a => a.DischargedAtUtc == null);
        if (wardId is not null) query = query.Where(a => a.Bed.WardId == wardId);
        // Those without a doctor yet are everyone's, so that nobody overlooks them.
        if (doctorUserId is not null)
            query = query.Where(a => a.Encounter!.AttendingDoctorId == doctorUserId
                || !dbContext.Admissions.Any(s => s.EncounterId == a.EncounterId));

        var rows = await query.OrderBy(a => a.Bed.Ward.Name).ThenBy(a => a.Bed.BedNumber)
            .Select(a => new
            {
                a.Id, a.PatientId, a.Patient.FirstName, a.Patient.LastName, a.Patient.MedicalRecordNumber,
                Ward = a.Bed.Ward.Name, a.Bed.BedNumber, a.AdmittedAtUtc, a.EncounterId,
                Stay = dbContext.Admissions.Where(s => s.EncounterId == a.EncounterId)
                    .Select(s => new
                    {
                        s.Id, s.AdmittedAtUtc, s.Reason, s.Status,
                        DoctorFirst = s.Encounter.AttendingDoctor.FirstName, DoctorLast = s.Encounter.AttendingDoctor.LastName, s.Encounter.AttendingDoctor.Username,
                        LastRound = dbContext.AdmissionNotes.Where(n => n.AdmissionId == s.Id && n.Kind == AdmissionNoteKind.WardRound).Max(n => (DateTime?)n.CreatedAtUtc)
                    }).FirstOrDefault()
            }).ToListAsync(cancellationToken);

        var encounters = rows.Where(r => r.Stay != null).Select(r => r.EncounterId!.Value).ToArray();
        var overdue = await CountOverdueAsync(encounters, cancellationToken);
        return [.. rows.Select(r => new InpatientRow(
            r.Stay?.Id, r.Id, r.PatientId, $"{r.FirstName} {r.LastName}", r.MedicalRecordNumber, r.Ward, r.BedNumber,
            r.Stay?.AdmittedAtUtc ?? r.AdmittedAtUtc, r.Stay is { } s ? PersonName.Of(s.DoctorFirst, s.DoctorLast, s.Username) : null,
            r.Stay?.Reason, r.Stay?.Status, r.Stay?.LastRound,
            r.Stay is null ? 0 : overdue.GetValueOrDefault(r.EncounterId!.Value)))];
    }

    private async Task<Dictionary<Guid, int>> CountOverdueAsync(Guid[] encounters, CancellationToken cancellationToken)
    {
        var schedules = await dbContext.MedicationSchedules.AsNoTracking().Where(s => encounters.Contains(s.Prescription.EncounterId))
            .Select(s => new { s.Prescription.EncounterId, Schedule = s }).ToListAsync(cancellationToken);
        var recorded = (await dbContext.MedicationDoses.AsNoTracking()
                .Where(d => encounters.Contains(d.Prescription.EncounterId) && d.VoidedAtUtc == null && d.DueAtUtc != null)
                .Select(d => new { d.PrescriptionId, d.DueAtUtc }).ToListAsync(cancellationToken))
            .Select(d => (d.PrescriptionId, d.DueAtUtc!.Value)).ToHashSet();
        return schedules.GroupBy(s => s.EncounterId).ToDictionary(g => g.Key, g => g.GroupBy(s => s.Schedule.PrescriptionId)
            .Sum(p => InpatientStay.DueTimes(clock, p.Select(s => s.Schedule), clock.UtcNow).Count(due => !recorded.Contains((p.Key, due)))));
    }

    public async Task<PagedResult<InpatientRow>> GetPastAsync(string? text, int page, CancellationToken cancellationToken = default)
    {
        page = Math.Clamp(page, 1, 10_000);
        var query = dbContext.Admissions.AsNoTracking().Where(a => a.Status == AdmissionStatus.Discharged);
        foreach (var word in (text ?? "").ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(5))
            query = query.Where(a => a.Patient.FirstName.ToLower().Contains(word) || a.Patient.LastName.ToLower().Contains(word)
                || a.Patient.MedicalRecordNumber.ToLower().Contains(word));
        var total = await query.CountAsync(cancellationToken);
        var rows = await query.OrderByDescending(a => a.LeftAtUtc).ThenBy(a => a.Id).Skip((page - 1) * PageSize).Take(PageSize)
            .Select(a => new
            {
                a.Id, a.PatientId, a.Patient.FirstName, a.Patient.LastName, a.Patient.MedicalRecordNumber, a.AdmittedAtUtc, a.Reason, a.DischargeType,
                DoctorFirst = a.Encounter.AttendingDoctor.FirstName, DoctorLast = a.Encounter.AttendingDoctor.LastName, a.Encounter.AttendingDoctor.Username,
                Bed = dbContext.BedAllocations.Where(b => b.EncounterId == a.EncounterId).OrderByDescending(b => b.AdmittedAtUtc)
                    .Select(b => new { b.Id, Ward = b.Bed.Ward.Name, b.Bed.BedNumber }).FirstOrDefault()
            }).ToListAsync(cancellationToken);
        return new PagedResult<InpatientRow>([.. rows.Select(a => new InpatientRow(
            a.Id, a.Bed?.Id ?? Guid.Empty, a.PatientId, $"{a.FirstName} {a.LastName}", a.MedicalRecordNumber, a.Bed?.Ward ?? "", a.Bed?.BedNumber ?? "",
            a.AdmittedAtUtc, PersonName.Of(a.DoctorFirst, a.DoctorLast, a.Username), a.Reason, a.DischargeType, null, 0))], total, page, PageSize);
    }

    public Task<Guid?> FindByEncounterAsync(Guid encounterId, CancellationToken cancellationToken = default) =>
        dbContext.Admissions.Where(a => a.EncounterId == encounterId).Select(a => (Guid?)a.Id).SingleOrDefaultAsync(cancellationToken);

    public async Task<AdmissionResponse?> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var a = await dbContext.Admissions.AsNoTracking()
            .Include(x => x.Patient).Include(x => x.Encounter).ThenInclude(e => e.AttendingDoctor).Include(x => x.Encounter).ThenInclude(e => e.Diagnoses)
            .Include(x => x.AdmittedByUser).Include(x => x.ApprovedByUser).Include(x => x.LeftRecordedByUser)
            .SingleOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (a is null) return null;

        var stayBeds = await dbContext.BedAllocations.AsNoTracking().Where(b => b.EncounterId == a.EncounterId).OrderBy(b => b.AdmittedAtUtc)
            .Select(b => new StayBed(b.Bed.Ward.Name, b.Bed.BedNumber, b.AdmittedAtUtc, b.DischargedAtUtc, b.DischargeReason)).ToListAsync(cancellationToken);
        var notes = await dbContext.AdmissionNotes.AsNoTracking().Where(n => n.AdmissionId == id).OrderByDescending(n => n.CreatedAtUtc).Take(MaxNotes)
            .Select(n => new { n.Id, n.Kind, n.Text, n.CreatedAtUtc, n.CreatedByUser.FirstName, n.CreatedByUser.LastName, n.CreatedByUser.Username })
            .ToListAsync(cancellationToken);
        var invoices = await dbContext.Invoices.AsNoTracking().Where(i => i.EncounterId == a.EncounterId && i.Status != InvoiceStatus.Voided)
            .Select(i => new { i.Status, i.TotalAmount, i.CreditedAmount, i.PaidAmount }).ToListAsync(cancellationToken);

        return new AdmissionResponse(
            a.Id, a.Version, a.PatientId, $"{a.Patient.FirstName} {a.Patient.LastName}", a.Patient.MedicalRecordNumber, a.Patient.DateOfBirth, a.Patient.Gender, a.Patient.Allergies,
            a.EncounterId, a.Encounter.AttendingDoctorId, PersonName.Of(a.Encounter.AttendingDoctor), a.Status, a.Reason, a.AdmittedAtUtc, PersonName.Of(a.AdmittedByUser),
            a.DischargeType, a.FinalDiagnosis, a.HospitalCourse, a.ConditionAtDischarge, a.DischargeMedication, a.FollowUp,
            a.ApprovedAtUtc, a.ApprovedByUser is null ? null : PersonName.Of(a.ApprovedByUser),
            a.LeftAtUtc, a.LeftRecordedByUser is null ? null : PersonName.Of(a.LeftRecordedByUser),
            InpatientStay.Nights(clock, a.AdmittedAtUtc, a.LeftAtUtc ?? clock.UtcNow), stayBeds,
            [.. notes.Select(n => new AdmissionNoteResponse(n.Id, n.Kind, n.Text, n.CreatedAtUtc, PersonName.Of(n.FirstName, n.LastName, n.Username)))],
            new StayBill(invoices.Where(i => i.Status == InvoiceStatus.Draft).Sum(i => i.TotalAmount),
                invoices.Where(i => i.Status != InvoiceStatus.Draft).Sum(i => i.TotalAmount - i.CreditedAmount - i.PaidAmount)),
            [.. a.Encounter.Diagnoses.Select(d => new DiagnosisResponse(d.Id, d.EncounterId, d.IcdCode, d.Description, d.DiagnosisType, d.CreatedAtUtc))]);
    }

    public async Task<Guid> AdmitAsync(AdmitPatientRequest request, CancellationToken cancellationToken = default)
    {
        var reason = Required(request.Reason, "Enter the reason for the admission.", 500);
        await using var transaction = await dbContext.BeginLockedAsync(
            [InpatientStay.Key(request.PatientId), InpatientStay.BedKey(request.BedId)], cancellationToken);
        if (!await dbContext.Patients.AnyAsync(p => p.Id == request.PatientId, cancellationToken)) throw new ArgumentException("Choose a patient from the list.");
        if (await dbContext.BedAllocations.AnyAsync(a => a.PatientId == request.PatientId && a.DischargedAtUtc == null, cancellationToken))
            throw new InvalidOperationException("This patient already has a bed. Transfer them instead.");

        var admission = await AddStayAsync(request.PatientId, null, request.DoctorUserId, reason, clock.UtcNow, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
        await beds.AllocateBedAsync(new AllocateBedRequest(request.BedId, request.PatientId, currentUser.Id, admission.EncounterId), cancellationToken);
        if (transaction is not null) await transaction.CommitAsync(cancellationToken);
        return admission.Id;
    }

    public async Task<Guid> RegisterAsync(Guid allocationId, RegisterStayRequest request, CancellationToken cancellationToken = default)
    {
        var reason = Required(request.Reason, "Enter the reason for the admission.", 500);
        var patientId = await dbContext.BedAllocations.Where(a => a.Id == allocationId).Select(a => (Guid?)a.PatientId).SingleOrDefaultAsync(cancellationToken)
            ?? throw new KeyNotFoundException("The bed allocation was not found.");
        await using var transaction = await dbContext.BeginLockedAsync([InpatientStay.Key(patientId)], cancellationToken);
        var allocation = await dbContext.BedAllocations.Include(a => a.Encounter).SingleAsync(a => a.Id == allocationId, cancellationToken);
        if (allocation.DischargedAtUtc is not null) throw new InvalidOperationException("This patient has already left the bed.");
        if (await dbContext.Admissions.AnyAsync(a => a.PatientId == patientId && a.LeftAtUtc == null, cancellationToken))
            throw new InvalidOperationException("The stay of this patient is already registered.");

        // An open encounter that was linked to the bed goes on; that of an outpatient visit has its own end.
        var encounter = allocation.Encounter is { IsClosed: false, AppointmentId: null } open && open.PatientId == patientId ? open : null;
        var admission = await AddStayAsync(patientId, encounter, request.DoctorUserId, reason, allocation.AdmittedAtUtc, cancellationToken);
        allocation.EncounterId = admission.EncounterId;
        await dbContext.SaveChangesAsync(cancellationToken);
        if (transaction is not null) await transaction.CommitAsync(cancellationToken);
        return admission.Id;
    }

    private async Task<Admission> AddStayAsync(
        Guid patientId, ClinicalEncounter? encounter, Guid? doctorUserId, string reason, DateTime admittedAt, CancellationToken cancellationToken)
    {
        var doctor = doctorUserId is { } chosen && chosen != Guid.Empty ? chosen
            : currentUser.Role == UserRoles.Doctor ? currentUser.Id : throw new ArgumentException("Choose the doctor in charge.");
        if (!await dbContext.Users.AnyAsync(u => u.Id == doctor && u.Role == UserRoles.Doctor && u.IsActive, cancellationToken))
            throw new ArgumentException("Choose the doctor in charge from the list.");

        if (encounter is null)
        {
            encounter = new ClinicalEncounter { PatientId = patientId, ChiefComplaint = reason, StartedAtUtc = admittedAt, CreatedAtUtc = clock.UtcNow };
            dbContext.ClinicalEncounters.Add(encounter);
        }
        (encounter.AttendingDoctorId, encounter.EncounterType) = (doctor, EncounterType.Inpatient);
        var admission = new Admission
        {
            PatientId = patientId, EncounterId = encounter.Id, Reason = reason, AdmittedAtUtc = admittedAt, AdmittedByUserId = currentUser.Id
        };
        dbContext.Admissions.Add(admission);
        return admission;
    }

    public async Task TransferAsync(Guid id, TransferPatientRequest request, CancellationToken cancellationToken = default)
    {
        var reason = Optional(request.Reason, "The reason", 500);
        var stay = await dbContext.Admissions.Where(a => a.Id == id).Select(a => new
            {
                a.PatientId,
                BedId = dbContext.BedAllocations.Where(b => b.EncounterId == a.EncounterId && b.DischargedAtUtc == null).Select(b => (Guid?)b.BedId).FirstOrDefault()
            }).SingleOrDefaultAsync(cancellationToken) ?? throw new KeyNotFoundException("The admission was not found.");
        await using var transaction = await dbContext.BeginLockedAsync(
            [InpatientStay.Key(stay.PatientId), InpatientStay.BedKey(request.BedId), InpatientStay.BedKey(stay.BedId ?? request.BedId)], cancellationToken);
        var admission = await LoadPresentAsync(id, cancellationToken);
        var allocation = await CurrentBedAsync(admission, cancellationToken);
        if (allocation.BedId != stay.BedId) throw new InvalidOperationException("Someone else moved this patient at the same time. Look at the page again.");
        if (allocation.BedId == request.BedId) throw new ArgumentException("The patient is already in this bed.");
        await beds.DischargePatientAsync(new DischargePatientRequest(allocation.Id, currentUser.Id, reason ?? "Transfer", request.BedId), cancellationToken);
        if (transaction is not null) await transaction.CommitAsync(cancellationToken);
    }

    public Task AddNoteAsync(Guid id, AddAdmissionNoteRequest request, CancellationToken cancellationToken = default)
    {
        var text = Required(request.Text, "Write the note first.", 4000);
        var kind = currentUser.Role switch
        {
            UserRoles.Doctor => AdmissionNoteKind.WardRound,
            UserRoles.Nurse => AdmissionNoteKind.Nursing,
            _ => throw new UnauthorizedAccessException("Only doctors and nurses write notes.")
        };
        return ChangeAsync(id, admission =>
        {
            dbContext.AdmissionNotes.Add(new AdmissionNote
            {
                AdmissionId = admission.Id, Kind = kind, Text = text, CreatedAtUtc = clock.UtcNow, CreatedByUserId = currentUser.Id
            });
            return Task.CompletedTask;
        }, cancellationToken);
    }

    public Task SaveSummaryAsync(Guid id, DischargeSummaryRequest request, CancellationToken cancellationToken = default)
    {
        OnlyDoctors();
        return ChangeAsync(id, async admission =>
        {
            if (admission.Status == AdmissionStatus.DischargeApproved)
                throw new InvalidOperationException("The discharge is already approved. Withdraw the approval to change the summary.");
            if (admission.Version != request.Version)
                throw new InvalidOperationException("Someone else changed the summary in the meantime. Your text was not saved; compare it with theirs.");
            var type = Optional(request.DischargeType, "The kind of discharge", 50);
            if (type is not null && !DischargeType.All.Contains(type)) throw new ArgumentException("Choose the kind of discharge from the list.");

            admission.DischargeType = type;
            admission.FinalDiagnosis = Optional(request.FinalDiagnosis, "The diagnosis", 1000);
            admission.HospitalCourse = Optional(request.HospitalCourse, "The course of the stay", 8000);
            admission.ConditionAtDischarge = Optional(request.ConditionAtDischarge, "The condition", 1000);
            admission.DischargeMedication = Optional(request.DischargeMedication, "The medication", 4000);
            admission.FollowUp = Optional(request.FollowUp, "The follow-up", 2000);
            if (!request.Approve) return;

            if (type is null || admission.FinalDiagnosis is null || admission.HospitalCourse is null)
                throw new ArgumentException("To approve the discharge, enter the kind of discharge, the diagnosis and the course of the stay.");
            (admission.Status, admission.ApprovedAtUtc, admission.ApprovedByUserId) = (AdmissionStatus.DischargeApproved, clock.UtcNow, currentUser.Id);
            // Now, so that accounts can finish the bill while the patient gets ready to leave.
            await dbContext.ChargeNightsAsync(admission, clock, currentUser.Id, cancellationToken);
        }, cancellationToken);
    }

    public Task WithdrawApprovalAsync(Guid id, CancellationToken cancellationToken = default)
    {
        OnlyDoctors();
        return ChangeAsync(id, admission =>
        {
            if (admission.Status != AdmissionStatus.DischargeApproved) throw new InvalidOperationException("The discharge is not approved.");
            (admission.Status, admission.ApprovedAtUtc, admission.ApprovedByUserId) = (AdmissionStatus.Admitted, null, null);
            return Task.CompletedTask;
        }, cancellationToken);
    }

    public Task RecordLeftAsync(Guid id, CancellationToken cancellationToken = default) => ChangeAsync(id, async admission =>
    {
        if (admission.Status != AdmissionStatus.DischargeApproved)
            throw new InvalidOperationException("A doctor has to approve the discharge first.");
        var now = clock.UtcNow;
        var allocation = await CurrentBedAsync(admission, cancellationToken);
        await beds.DischargePatientAsync(new DischargePatientRequest(allocation.Id, currentUser.Id, admission.DischargeType), cancellationToken);
        await dbContext.ChargeNightsAsync(admission, clock, currentUser.Id, cancellationToken);

        (admission.Status, admission.LeftAtUtc, admission.LeftRecordedByUserId) = (AdmissionStatus.Discharged, now, currentUser.Id);
        await dbContext.EndSchedulesAsync(dbContext.Prescriptions.Where(p => p.EncounterId == admission.EncounterId), now, cancellationToken);
        var encounter = await dbContext.ClinicalEncounters.SingleAsync(e => e.Id == admission.EncounterId, cancellationToken);
        encounter.IsClosed = true;
        encounter.EndedAtUtc = encounter.UpdatedAtUtc = now;
        await dbContext.ChargeConsultationAsync(encounter, currentUser.Id, cancellationToken);
    }, cancellationToken);

    /// <summary>Changes a stay that has not ended, one change at a time.</summary>
    private async Task ChangeAsync(Guid id, Func<Admission, Task> change, CancellationToken cancellationToken)
    {
        var stay = await dbContext.Admissions.Where(a => a.Id == id).Select(a => new { a.PatientId, a.EncounterId }).SingleOrDefaultAsync(cancellationToken)
            ?? throw new KeyNotFoundException("The admission was not found.");
        await using var transaction = await dbContext.BeginLockedAsync([InpatientStay.Key(stay.PatientId)], cancellationToken);
        await change(await LoadPresentAsync(id, cancellationToken));
        await dbContext.SaveChangesAsync(cancellationToken);
        if (transaction is not null) await transaction.CommitAsync(cancellationToken);
    }

    private async Task<Admission> LoadPresentAsync(Guid id, CancellationToken cancellationToken)
    {
        var admission = await dbContext.Admissions.SingleAsync(a => a.Id == id, cancellationToken);
        return admission.LeftAtUtc is null ? admission : throw new InvalidOperationException("This patient has already left the hospital.");
    }

    private Task<BedAllocation> CurrentBedAsync(Admission admission, CancellationToken cancellationToken) =>
        dbContext.BedAllocations.SingleAsync(a => a.EncounterId == admission.EncounterId && a.DischargedAtUtc == null, cancellationToken);

    private void OnlyDoctors()
    {
        if (currentUser.Role != UserRoles.Doctor) throw new UnauthorizedAccessException("Only a doctor writes the summary and approves a discharge.");
    }

    private static string Required(string? text, string message, int max) =>
        Optional(text, "The text", max) ?? throw new ArgumentException(message);

    private static string? Optional(string? text, string name, int max)
    {
        text = text?.Trim();
        if (text?.Length > max) throw new ArgumentException($"{name} can have at most {max} characters.");
        return string.IsNullOrEmpty(text) ? null : text;
    }
}
