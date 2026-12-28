using System.Globalization;
using HospitalMS.Business.Models;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Constants;
using HospitalMS.Common.Time;
using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace HospitalMS.Business.Services;

/// <summary>
/// Giving medication on the ward. It records what nurses do; stock and charges belong to dispensing by the pharmacy.
/// </summary>
public interface IMedicationRoundService
{
    Task<IReadOnlyList<MedicationChartRow>> GetChartAsync(Guid admissionId, CancellationToken cancellationToken = default);
    /// <summary>Every dose that is overdue or due within twelve hours, the earliest first.</summary>
    Task<IReadOnlyList<DueDose>> GetDueAsync(Guid? wardId, CancellationToken cancellationToken = default);
    Task SetTimesAsync(Guid prescriptionId, SetMedicationTimesRequest request, CancellationToken cancellationToken = default);
    Task RecordAsync(Guid prescriptionId, RecordDoseRequest request, CancellationToken cancellationToken = default);
    Task VoidAsync(Guid doseId, VoidDoseRequest request, CancellationToken cancellationToken = default);
}

public sealed class MedicationRoundService(HospitalDbContext dbContext, HospitalClock clock, ICurrentUser currentUser) : IMedicationRoundService
{
    /// <summary>How far ahead a nurse can see and record doses, for the next shift.</summary>
    private static readonly TimeSpan Ahead = TimeSpan.FromHours(12);
    private const int MaxTimes = 12;

    public async Task<IReadOnlyList<MedicationChartRow>> GetChartAsync(Guid admissionId, CancellationToken cancellationToken = default)
    {
        var encounterId = await dbContext.Admissions.Where(a => a.Id == admissionId).Select(a => (Guid?)a.EncounterId).SingleOrDefaultAsync(cancellationToken)
            ?? throw new KeyNotFoundException("The admission was not found.");
        var prescriptions = await dbContext.Prescriptions.AsNoTracking().Where(p => p.EncounterId == encounterId).OrderBy(p => p.PrescribedAtUtc)
            .Select(p => new { p.Id, p.Medication.GenericName, p.Medication.Strength, p.Dose, p.Frequency, p.DurationDays, p.Instructions, p.Status })
            .ToListAsync(cancellationToken);
        var schedules = (await dbContext.MedicationSchedules.AsNoTracking().Where(s => s.Prescription.EncounterId == encounterId).ToListAsync(cancellationToken))
            .ToLookup(s => s.PrescriptionId);
        var doses = (await dbContext.MedicationDoses.AsNoTracking().Where(d => d.Prescription.EncounterId == encounterId)
                .OrderByDescending(d => d.HappenedAtUtc)
                .Select(d => new
                {
                    d.PrescriptionId, d.Id, d.DueAtUtc, d.Status, d.HappenedAtUtc, d.Remark, d.VoidedAtUtc, d.VoidReason,
                    d.RecordedByUser.FirstName, d.RecordedByUser.LastName, d.RecordedByUser.Username,
                    VoidedFirst = d.VoidedByUser!.FirstName, VoidedLast = d.VoidedByUser.LastName, VoidedUsername = d.VoidedByUser.Username
                }).ToListAsync(cancellationToken)).ToLookup(d => d.PrescriptionId);

        var now = clock.UtcNow;
        return [.. prescriptions.Select(p =>
        {
            var recorded = doses[p.Id].Where(d => d.VoidedAtUtc is null).Select(d => d.DueAtUtc).ToHashSet();
            return new MedicationChartRow(
                p.Id, $"{p.GenericName} {p.Strength}".Trim(), p.Dose, p.Frequency, p.DurationDays, p.Instructions, p.Status,
                Running(schedules[p.Id], now)?.Times,
                [.. InpatientStay.DueTimes(clock, schedules[p.Id], now + Ahead).Where(due => !recorded.Contains(due)).Order()],
                [.. doses[p.Id].Select(d => new DoseResponse(d.Id, d.DueAtUtc, d.Status, d.HappenedAtUtc, d.Remark,
                    PersonName.Of(d.FirstName, d.LastName, d.Username), d.VoidedAtUtc,
                    d.VoidedAtUtc is null ? null : PersonName.Of(d.VoidedFirst, d.VoidedLast, d.VoidedUsername), d.VoidReason))]);
        })];
    }

    public async Task<IReadOnlyList<DueDose>> GetDueAsync(Guid? wardId, CancellationToken cancellationToken = default)
    {
        var stays = await dbContext.Admissions.AsNoTracking().Where(a => a.LeftAtUtc == null)
            .Join(dbContext.BedAllocations.Where(b => b.DischargedAtUtc == null && (wardId == null || b.Bed.WardId == wardId)),
                a => a.EncounterId, b => b.EncounterId, (a, b) => new
                {
                    a.Id, a.EncounterId, a.Patient.FirstName, a.Patient.LastName, a.Patient.MedicalRecordNumber, a.Patient.Allergies,
                    Ward = b.Bed.Ward.Name, b.Bed.BedNumber
                }).ToDictionaryAsync(a => a.EncounterId, cancellationToken);
        var encounters = stays.Keys.ToArray();
        var schedules = await dbContext.MedicationSchedules.AsNoTracking().Where(s => encounters.Contains(s.Prescription.EncounterId))
            .Select(s => new
            {
                Schedule = s, s.Prescription.EncounterId, s.Prescription.Dose, s.Prescription.Instructions,
                s.Prescription.Medication.GenericName, s.Prescription.Medication.Strength
            }).ToListAsync(cancellationToken);
        var recorded = (await dbContext.MedicationDoses.AsNoTracking()
                .Where(d => encounters.Contains(d.Prescription.EncounterId) && d.VoidedAtUtc == null && d.DueAtUtc != null)
                .Select(d => new { d.PrescriptionId, d.DueAtUtc }).ToListAsync(cancellationToken))
            .Select(d => (d.PrescriptionId, d.DueAtUtc!.Value)).ToHashSet();

        return [.. schedules
            .SelectMany(s => InpatientStay.DueTimes(clock, [s.Schedule], clock.UtcNow + Ahead)
                .Where(due => !recorded.Contains((s.Schedule.PrescriptionId, due)))
                .Select(due => (s, due, stay: stays[s.EncounterId])))
            .OrderBy(d => d.due).ThenBy(d => d.stay.Ward).ThenBy(d => d.stay.BedNumber)
            .Select(d => new DueDose(d.stay.Id, d.s.Schedule.PrescriptionId, $"{d.stay.FirstName} {d.stay.LastName}", d.stay.MedicalRecordNumber, d.stay.Allergies,
                d.stay.Ward, d.stay.BedNumber, $"{d.s.GenericName} {d.s.Strength}".Trim(), d.s.Dose, d.s.Instructions, d.due))];
    }

    public Task SetTimesAsync(Guid prescriptionId, SetMedicationTimesRequest request, CancellationToken cancellationToken = default) =>
        ChangeAsync(prescriptionId, async (prescription, _) =>
        {
            var times = Normalize(request.Times);
            var now = clock.UtcNow;
            var schedules = await dbContext.MedicationSchedules.Where(s => s.PrescriptionId == prescriptionId).ToListAsync(cancellationToken);
            var running = Running(schedules, now);
            if ((running?.Times ?? "") != (request.Previous ?? ""))
                throw new InvalidOperationException("Someone else changed these times in the meantime. Look at them again.");
            if (times == (running?.Times ?? "")) return;
            if (times == "" && currentUser.Role != UserRoles.Doctor) throw new UnauthorizedAccessException("Only a doctor stops a medication.");
            if (times != "" && prescription.Status is not (PrescriptionStatus.Active or PrescriptionStatus.Dispensed))
                throw new InvalidOperationException($"This prescription is {prescription.Status.ToLowerInvariant()}.");

            // The days of the prescription count from the first times, however often they change.
            var end = prescription.DurationDays is { } days and > 0 ? (schedules.Count == 0 ? now : schedules.Min(s => s.FromUtc)).AddDays(days) : (DateTime?)null;
            if (times != "" && end <= now)
                throw new InvalidOperationException($"The {prescription.DurationDays} days of this prescription are over. It needs a new prescription.");
            running?.UntilUtc = now;
            if (times != "")
                dbContext.MedicationSchedules.Add(new MedicationSchedule
                {
                    PrescriptionId = prescriptionId, Times = times, FromUtc = now, UntilUtc = end, CreatedByUserId = currentUser.Id
                });
        }, cancellationToken);

    private static MedicationSchedule? Running(IEnumerable<MedicationSchedule> schedules, DateTime now) =>
        schedules.SingleOrDefault(s => s.UntilUtc is null || s.UntilUtc > now);

    private static string Normalize(IReadOnlyList<string>? times)
    {
        var parsed = new SortedSet<TimeOnly>();
        foreach (var time in (times ?? []).Where(t => !string.IsNullOrWhiteSpace(t)))
            parsed.Add(TimeOnly.TryParseExact(time.Trim(), ["HH:mm", "H:mm"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var t)
                ? t : throw new ArgumentException($"\"{(time.Length > 20 ? time[..20] : time)}\" is not a time. Write times such as 08:00, 14:00."));
        if (parsed.Count > MaxTimes) throw new ArgumentException($"Enter at most {MaxTimes} times a day.");
        return string.Join(',', parsed.Select(t => t.ToString("HH:mm", CultureInfo.InvariantCulture)));
    }

    public Task RecordAsync(Guid prescriptionId, RecordDoseRequest request, CancellationToken cancellationToken = default) =>
        ChangeAsync(prescriptionId, async (prescription, admission) =>
        {
            if (request.Id == Guid.Empty) throw new ArgumentException("The dose has no id. Load the page again.");
            if (!DoseStatus.All.Contains(request.Status)) throw new ArgumentException("Choose what happened with the dose.");
            var remark = Text(request.Remark);
            if (request.Status != DoseStatus.Given && remark is null) throw new ArgumentException("Enter why the dose was not given.");
            var now = clock.UtcNow;
            var happened = request.HappenedAtUtc?.ToUniversalTime() ?? now;
            if (happened > now.AddMinutes(1)) throw new ArgumentException("The time cannot be in the future.");
            if (happened < admission.AdmittedAtUtc.AddMinutes(-1)) throw new ArgumentException("The time cannot be before the admission.");
            if (await dbContext.MedicationDoses.AnyAsync(d => d.Id == request.Id, cancellationToken))
                throw new InvalidOperationException("This dose has already been recorded.");

            var due = request.DueAtUtc?.ToUniversalTime();
            if (due is null)
            {
                if (request.Status != DoseStatus.Given) throw new ArgumentException("Only a dose on the schedule can be refused or withheld.");
                if (prescription.Status is not (PrescriptionStatus.Active or PrescriptionStatus.Dispensed))
                    throw new InvalidOperationException($"This prescription is {prescription.Status.ToLowerInvariant()}.");
            }
            else
            {
                var schedules = await dbContext.MedicationSchedules.AsNoTracking().Where(s => s.PrescriptionId == prescriptionId).ToListAsync(cancellationToken);
                if (!InpatientStay.DueTimes(clock, schedules, now + Ahead).Contains(due.Value))
                    throw new InvalidOperationException("This dose is no longer due, because the times were changed. Look at the chart again.");
                if (await dbContext.MedicationDoses.AnyAsync(d => d.PrescriptionId == prescriptionId && d.DueAtUtc == due && d.VoidedAtUtc == null, cancellationToken))
                    throw new InvalidOperationException("Someone else has already recorded this dose.");
            }

            dbContext.MedicationDoses.Add(new MedicationDose
            {
                Id = request.Id, PrescriptionId = prescriptionId, DueAtUtc = due, Status = request.Status, HappenedAtUtc = happened,
                Remark = remark, RecordedAtUtc = now, RecordedByUserId = currentUser.Id
            });
        }, cancellationToken);

    public async Task VoidAsync(Guid doseId, VoidDoseRequest request, CancellationToken cancellationToken = default)
    {
        var reason = Text(request.Reason) ?? throw new ArgumentException("Enter what was wrong with the record.");
        var prescriptionId = await dbContext.MedicationDoses.Where(d => d.Id == doseId).Select(d => (Guid?)d.PrescriptionId).SingleOrDefaultAsync(cancellationToken)
            ?? throw new KeyNotFoundException("The dose was not found.");
        await ChangeAsync(prescriptionId, async (_, _) =>
        {
            var dose = await dbContext.MedicationDoses.SingleAsync(d => d.Id == doseId, cancellationToken);
            if (dose.VoidedAtUtc is not null) throw new InvalidOperationException("This record has already been marked as wrong.");
            (dose.VoidedAtUtc, dose.VoidedByUserId, dose.VoidReason) = (clock.UtcNow, currentUser.Id, reason);
        }, cancellationToken);
    }

    private static string? Text(string? text)
    {
        text = text?.Trim();
        if (text?.Length > 500) throw new ArgumentException("The remark can have at most 500 characters.");
        return string.IsNullOrEmpty(text) ? null : text;
    }

    /// <summary>Only while the patient is in the hospital, and one change of a stay at a time.</summary>
    private async Task ChangeAsync(Guid prescriptionId, Func<Prescription, Admission, Task> change, CancellationToken cancellationToken)
    {
        if (currentUser.Role is not (UserRoles.Doctor or UserRoles.Nurse)) throw new UnauthorizedAccessException("Only doctors and nurses record medication.");
        var patientId = await dbContext.Prescriptions.Where(p => p.Id == prescriptionId).Select(p => (Guid?)p.PatientId).SingleOrDefaultAsync(cancellationToken)
            ?? throw new KeyNotFoundException("The prescription was not found.");
        await using var transaction = await dbContext.BeginLockedAsync([InpatientStay.Key(patientId)], cancellationToken);
        var prescription = await dbContext.Prescriptions.SingleAsync(p => p.Id == prescriptionId, cancellationToken);
        var admission = await dbContext.Admissions.SingleOrDefaultAsync(a => a.EncounterId == prescription.EncounterId, cancellationToken)
            ?? throw new InvalidOperationException("This prescription does not belong to a stay in the hospital.");
        if (admission.LeftAtUtc is not null) throw new InvalidOperationException("This patient has already left the hospital.");
        await change(prescription, admission);
        await dbContext.SaveChangesAsync(cancellationToken);
        if (transaction is not null) await transaction.CommitAsync(cancellationToken);
    }
}
