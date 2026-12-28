using HospitalMS.Business.Models;
using HospitalMS.Common.Time;
using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace HospitalMS.Business.Services;

public interface IVisitQueueService
{
    /// <summary>The visits of a day in hospital time; today when no date is given.</summary>
    Task<VisitBoard> GetBoardAsync(DateOnly? date, Guid? doctorUserId, IReadOnlyCollection<string> statuses, string? text, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<UnbilledVisit>> GetUnbilledAsync(int days, CancellationToken cancellationToken = default);
}

public sealed class VisitQueueService(HospitalDbContext dbContext, HospitalClock clock) : IVisitQueueService
{
    private const int MaxVisits = 500;

    public async Task<VisitBoard> GetBoardAsync(
        DateOnly? date, Guid? doctorUserId, IReadOnlyCollection<string> statuses, string? text, CancellationToken cancellationToken = default)
    {
        var day = date ?? clock.Today;
        if (day.Year is < 2000 or > 2200) throw new ArgumentException("Choose a valid date.");
        var (from, to) = clock.Day(day);

        // By arrival too: a walk-in just before midnight may have got a time after it.
        var ofTheDay = dbContext.Appointments.AsNoTracking().Where(a =>
            (a.ScheduledAtUtc >= from && a.ScheduledAtUtc < to) || (a.ArrivedAtUtc >= from && a.ArrivedAtUtc < to));
        if (doctorUserId is { } doctorId) ofTheDay = ofTheDay.Where(a => a.DoctorUserId == doctorId);
        var counts = await ofTheDay.GroupBy(a => a.Status).Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => g.Key, g => g.Count, cancellationToken);
        var arrived = await ofTheDay.CountAsync(a => a.ArrivedAtUtc != null, cancellationToken);
        var walkIns = await ofTheDay.CountAsync(a => a.IsWalkIn, cancellationToken);

        var query = ofTheDay;
        if (statuses.Count > 0) query = query.Where(a => statuses.Contains(a.Status));
        foreach (var word in (text ?? "").ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries))
            query = query.Where(a =>
                a.Patient.FirstName.ToLower().Contains(word) || a.Patient.LastName.ToLower().Contains(word)
                || a.Patient.MedicalRecordNumber.ToLower().Contains(word)
                || (a.Patient.PhoneNumber != null && a.Patient.PhoneNumber.Contains(word)));

        var visits = await query
            .OrderBy(a => a.ArrivedAtUtc ?? a.ScheduledAtUtc).ThenBy(a => a.Id)
            .Take(MaxVisits)
            .Select(a => new VisitItem(
                a.Id, a.PatientId, a.Patient.FirstName + " " + a.Patient.LastName, a.Patient.MedicalRecordNumber,
                a.Patient.PhoneNumber, a.Patient.DateOfBirth, a.DoctorUserId,
                (a.DoctorUser.FirstName + " " + a.DoctorUser.LastName).Trim() == ""
                    ? a.DoctorUser.Username
                    : (a.DoctorUser.FirstName + " " + a.DoctorUser.LastName).Trim(),
                a.ScheduledAtUtc, a.DurationMinutes, a.Status, a.Type, a.Reason, a.IsWalkIn, a.ArrivedAtUtc, a.QueueNumber,
                a.StatusChanges.Where(c => c.ToStatus == a.Status && c.FromStatus != c.ToStatus).Max(c => (DateTime?)c.ChangedAtUtc),
                a.PreConsultVitals == null ? null : new AppointmentVitalsResponse(
                    a.PreConsultVitals.Id, a.PreConsultVitals.AppointmentId, a.PreConsultVitals.RecordedByUserId,
                    a.PreConsultVitals.RecordedByUser.Username, a.PreConsultVitals.RecordedAtUtc,
                    a.PreConsultVitals.HeightCm, a.PreConsultVitals.WeightKg, a.PreConsultVitals.TemperatureCelsius,
                    a.PreConsultVitals.BloodPressureSystolic, a.PreConsultVitals.BloodPressureDiastolic,
                    a.PreConsultVitals.HeartRateBpm, a.PreConsultVitals.RespiratoryRate, a.PreConsultVitals.OxygenSaturationPct,
                    a.PreConsultVitals.Notes),
                dbContext.ClinicalEncounters.Where(e => e.AppointmentId == a.Id && !e.IsClosed).Select(e => (Guid?)e.Id).FirstOrDefault(),
                dbContext.LabOrders.Count(o => o.Encounter.AppointmentId == a.Id
                    && o.Status != LabOrderStatus.Resulted && o.Status != LabOrderStatus.Cancelled)
                    + dbContext.ImagingRequests.Count(r => r.Encounter.AppointmentId == a.Id
                        && r.Status != ImagingRequestStatus.Reported && r.Status != ImagingRequestStatus.Cancelled),
                dbContext.LabOrders.Count(o => o.Encounter.AppointmentId == a.Id
                    && o.Status == LabOrderStatus.Resulted && (o.ReviewedAtUtc == null || o.ReviewedAtUtc < o.ResultedAtUtc))
                    + dbContext.ImagingRequests.Count(r => r.Encounter.AppointmentId == a.Id
                        && r.Status == ImagingRequestStatus.Reported && r.ReviewedAtUtc == null)))
            .ToListAsync(cancellationToken);

        return new VisitBoard(day, counts, arrived, walkIns, visits);
    }

    public async Task<IReadOnlyList<UnbilledVisit>> GetUnbilledAsync(int days, CancellationToken cancellationToken = default)
    {
        var since = clock.UtcNow.AddDays(-Math.Clamp(days, 1, 365));
        var rows = await dbContext.ClinicalEncounters.AsNoTracking()
            .Where(e => e.IsClosed && e.EndedAtUtc >= since
                     && !dbContext.Invoices.Any(i => i.EncounterId == e.Id && i.Status != InvoiceStatus.Voided))
            .OrderBy(e => e.EndedAtUtc)
            .Take(MaxVisits)
            .Select(e => new
            {
                e.Id, e.PatientId, e.Patient.FirstName, e.Patient.LastName, e.Patient.MedicalRecordNumber, e.EndedAtUtc,
                DoctorFirst = e.AttendingDoctor.FirstName, DoctorLast = e.AttendingDoctor.LastName, e.AttendingDoctor.Username
            })
            .ToListAsync(cancellationToken);
        return rows.Select(e => new UnbilledVisit(
            e.Id, e.PatientId, $"{e.FirstName} {e.LastName}", e.MedicalRecordNumber,
            PersonName.Of(e.DoctorFirst, e.DoctorLast, e.Username), e.EndedAtUtc!.Value)).ToArray();
    }
}
