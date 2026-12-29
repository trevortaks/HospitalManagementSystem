using HospitalMS.Business.Models;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Constants;
using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace HospitalMS.Business.Services;

/// <param name="BeforeUtc">Only events before this moment: the NextBeforeUtc of the page before.</param>
/// <param name="FromUtc">Only events from this moment on.</param>
public sealed record TimelineQuery(string? Type = null, DateTime? FromUtc = null, DateTime? BeforeUtc = null, int Take = 30);

public interface IPatientTimelineService
{
    /// <summary>For staff: what their role may already open elsewhere, in one list. Null when there is no such patient.</summary>
    Task<PatientTimeline?> GetAsync(Guid patientId, TimelineQuery query, CancellationToken cancellationToken = default);

    /// <summary>For the signed-in patient: their own appointments, visits and prescriptions, without staff notes. Null without a linked record.</summary>
    Task<PatientTimeline?> GetOwnAsync(TimelineQuery query, CancellationToken cancellationToken = default);
}

public sealed class PatientTimelineService(
    HospitalDbContext dbContext, ICurrentUser currentUser, HospitalIdentity hospital) : IPatientTimelineService
{
    private const int MaxTake = 100;

    /// <summary>Events at the very same moment as the last one on a page have to be on it as well.</summary>
    private const int Spare = 25;

    private static readonly string[] Scheduling = [TimelineEventType.Appointment, TimelineEventType.Arrival];
    private static readonly string[] Clinical =
        [TimelineEventType.Observation, TimelineEventType.Encounter, TimelineEventType.Diagnosis, TimelineEventType.Lab, TimelineEventType.Imaging];

    /// <summary>The same limits as the pages and endpoints for each kind of record.</summary>
    public static string[] TypesFor(string role) => role switch
    {
        UserRoles.Admin or UserRoles.Doctor => TimelineEventType.All,
        UserRoles.Nurse => [.. Scheduling, .. Clinical],
        UserRoles.Receptionist => [.. Scheduling, TimelineEventType.Billing],
        UserRoles.Patient => [TimelineEventType.Appointment, TimelineEventType.Encounter, TimelineEventType.Prescription],
        _ => []
    };

    public async Task<PatientTimeline?> GetAsync(Guid patientId, TimelineQuery query, CancellationToken cancellationToken = default)
    {
        if (currentUser.Role == UserRoles.Patient) throw new UnauthorizedAccessException("Patients see their own timeline in the portal.");
        return await dbContext.Patients.AnyAsync(p => p.Id == patientId, cancellationToken)
            ? await ReadAsync(patientId, query, TypesFor(currentUser.Role), forPatient: false, cancellationToken)
            : null;
    }

    public async Task<PatientTimeline?> GetOwnAsync(TimelineQuery query, CancellationToken cancellationToken = default)
    {
        var userId = currentUser.Id;
        var patientId = await dbContext.Users.Where(u => u.Id == userId).Select(u => u.LinkedPatientId).SingleOrDefaultAsync(cancellationToken);
        return patientId is { } id
            ? await ReadAsync(id, query, TypesFor(UserRoles.Patient), forPatient: true, cancellationToken)
            : null;
    }

    private async Task<PatientTimeline> ReadAsync(
        Guid patientId, TimelineQuery query, string[] allowed, bool forPatient, CancellationToken cancellationToken)
    {
        if (query.Type is not null && !TimelineEventType.All.Contains(query.Type)) throw new ArgumentException("Choose a kind of event from the list.");
        if (allowed.Length == 0 || (query.Type is not null && !allowed.Contains(query.Type)))
            throw new UnauthorizedAccessException("Your role cannot see these records.");

        var take = Math.Clamp(query.Take, 1, MaxTake);
        var limit = take + Spare;
        // Appointments lie ahead too, so without a limit the list starts with the one furthest away.
        var before = query.BeforeUtc ?? DateTime.MaxValue;
        var from = query.FromUtc ?? DateTime.MinValue;
        before = DateTime.SpecifyKind(before, DateTimeKind.Utc);
        from = DateTime.SpecifyKind(from, DateTimeKind.Utc);
        var events = new List<TimelineEvent>();
        bool Wants(string type) => allowed.Contains(type) && (query.Type is null || query.Type == type);

        if (Wants(TimelineEventType.Appointment))
            events.AddRange((await dbContext.Appointments.AsNoTracking()
                    .Where(a => a.PatientId == patientId && a.ScheduledAtUtc < before && a.ScheduledAtUtc >= from)
                    .OrderByDescending(a => a.ScheduledAtUtc).Take(limit)
                    .Select(a => new { a.Id, a.ScheduledAtUtc, a.Type, a.Reason, a.Status, a.IsWalkIn, a.DoctorUser.FirstName, a.DoctorUser.LastName, a.DoctorUser.Username })
                    .ToListAsync(cancellationToken))
                .Select(a => new TimelineEvent(a.ScheduledAtUtc, TimelineEventType.Appointment,
                    a.Type == AppointmentType.FollowUp ? "Follow-up appointment" : a.IsWalkIn ? "Walk-in visit" : "Appointment",
                    a.Reason, a.Status, PersonName.Of(a.FirstName, a.LastName, a.Username), a.Id)));

        if (Wants(TimelineEventType.Arrival))
            events.AddRange((await dbContext.Appointments.AsNoTracking()
                    .Where(a => a.PatientId == patientId && a.ArrivedAtUtc < before && a.ArrivedAtUtc >= from)
                    .OrderByDescending(a => a.ArrivedAtUtc).Take(limit)
                    .Select(a => new { a.Id, a.ArrivedAtUtc, a.QueueNumber })
                    .ToListAsync(cancellationToken))
                .Select(a => new TimelineEvent(a.ArrivedAtUtc!.Value, TimelineEventType.Arrival, "Checked in",
                    a.QueueNumber is { } number ? $"Queue number {number}" : null, null, null, a.Id)));

        if (Wants(TimelineEventType.Observation))
        {
            events.AddRange((await dbContext.AppointmentVitals.AsNoTracking()
                    .Where(v => v.Appointment.PatientId == patientId && v.RecordedAtUtc < before && v.RecordedAtUtc >= from)
                    .OrderByDescending(v => v.RecordedAtUtc).Take(limit)
                    .Select(v => new
                    {
                        v.AppointmentId, v.RecordedAtUtc, v.TemperatureCelsius, v.HeartRateBpm, v.BloodPressureSystolic, v.BloodPressureDiastolic,
                        v.OxygenSaturationPct, v.Notes, v.RecordedByUser.FirstName, v.RecordedByUser.LastName, v.RecordedByUser.Username
                    })
                    .ToListAsync(cancellationToken))
                .Select(v => new TimelineEvent(v.RecordedAtUtc, TimelineEventType.Observation, "Nursing observations",
                    Vitals(v.TemperatureCelsius, v.HeartRateBpm, v.BloodPressureSystolic, v.BloodPressureDiastolic, v.OxygenSaturationPct, v.Notes),
                    null, PersonName.Of(v.FirstName, v.LastName, v.Username), v.AppointmentId)));
            events.AddRange((await dbContext.VitalSigns.AsNoTracking()
                    .Where(v => v.Encounter.PatientId == patientId && v.RecordedAtUtc < before && v.RecordedAtUtc >= from)
                    .OrderByDescending(v => v.RecordedAtUtc).Take(limit)
                    .Select(v => new
                    {
                        v.EncounterId, v.RecordedAtUtc, v.TemperatureCelsius, v.HeartRateBpm, v.BloodPressureSystolic, v.BloodPressureDiastolic,
                        v.OxygenSaturationPct, v.Notes, v.RecordedByUser.FirstName, v.RecordedByUser.LastName, v.RecordedByUser.Username
                    })
                    .ToListAsync(cancellationToken))
                .Select(v => new TimelineEvent(v.RecordedAtUtc, TimelineEventType.Observation, "Vital signs during the encounter",
                    Vitals(v.TemperatureCelsius, v.HeartRateBpm, v.BloodPressureSystolic, v.BloodPressureDiastolic, v.OxygenSaturationPct, v.Notes),
                    null, PersonName.Of(v.FirstName, v.LastName, v.Username), v.EncounterId)));
        }

        if (Wants(TimelineEventType.Encounter))
            events.AddRange((await dbContext.ClinicalEncounters.AsNoTracking()
                    .Where(e => e.PatientId == patientId && e.StartedAtUtc < before && e.StartedAtUtc >= from)
                    .OrderByDescending(e => e.StartedAtUtc).Take(limit)
                    .Select(e => new
                    {
                        e.Id, e.StartedAtUtc, e.EncounterType, e.ChiefComplaint, e.Assessment, e.FollowUpNotes, e.IsClosed,
                        e.AttendingDoctor.FirstName, e.AttendingDoctor.LastName, e.AttendingDoctor.Username
                    })
                    .ToListAsync(cancellationToken))
                .Select(e => new TimelineEvent(e.StartedAtUtc, TimelineEventType.Encounter, $"{e.EncounterType} encounter",
                    Join(e.ChiefComplaint, e.Assessment, e.FollowUpNotes is null ? null : $"Follow-up: {e.FollowUpNotes}"),
                    e.IsClosed ? "Closed" : "Open", PersonName.Of(e.FirstName, e.LastName, e.Username), e.Id)));

        if (Wants(TimelineEventType.Diagnosis))
            events.AddRange((await dbContext.Diagnoses.AsNoTracking()
                    .Where(d => d.Encounter.PatientId == patientId && d.CreatedAtUtc < before && d.CreatedAtUtc >= from)
                    .OrderByDescending(d => d.CreatedAtUtc).Take(limit)
                    .Select(d => new { d.EncounterId, d.CreatedAtUtc, d.IcdCode, d.Description, d.DiagnosisType })
                    .ToListAsync(cancellationToken))
                .Select(d => new TimelineEvent(d.CreatedAtUtc, TimelineEventType.Diagnosis, $"{d.IcdCode} {d.Description}", null, d.DiagnosisType, null, d.EncounterId)));

        if (Wants(TimelineEventType.Lab))
        {
            events.AddRange((await dbContext.LabOrders.AsNoTracking()
                    .Where(o => o.PatientId == patientId && o.OrderedAtUtc < before && o.OrderedAtUtc >= from)
                    .OrderByDescending(o => o.OrderedAtUtc).Take(limit)
                    .Select(o => new { o.Id, o.OrderedAtUtc, o.Panel.Name, o.Priority, o.Status, o.OrderedByUser.FirstName, o.OrderedByUser.LastName, o.OrderedByUser.Username })
                    .ToListAsync(cancellationToken))
                .Select(o => new TimelineEvent(o.OrderedAtUtc, TimelineEventType.Lab, $"Lab order: {o.Name}", o.Priority, o.Status, PersonName.Of(o.FirstName, o.LastName, o.Username), o.Id)));
            events.AddRange((await dbContext.LabOrders.AsNoTracking()
                    .Where(o => o.PatientId == patientId && o.ResultedAtUtc < before && o.ResultedAtUtc >= from)
                    .OrderByDescending(o => o.ResultedAtUtc).Take(limit)
                    .Select(o => new { o.Id, o.ResultedAtUtc, o.Panel.Name, o.ReviewedAtUtc, Results = o.Results.Select(r => new { r.AnalyteName, r.Value, r.Unit, r.Flag }).ToList() })
                    .ToListAsync(cancellationToken))
                .Select(o => new TimelineEvent(o.ResultedAtUtc!.Value, TimelineEventType.Lab, $"Lab results: {o.Name}",
                    string.Join(", ", o.Results.Select(r => $"{r.AnalyteName} {r.Value} {r.Unit}".TrimEnd() + (r.Flag == LabResultFlag.Normal ? "" : $" ({r.Flag})"))),
                    o.ReviewedAtUtc >= o.ResultedAtUtc ? "Reviewed" : "Awaiting review", null, o.Id)));
        }

        if (Wants(TimelineEventType.Imaging))
        {
            events.AddRange((await dbContext.ImagingRequests.AsNoTracking()
                    .Where(r => r.PatientId == patientId && r.RequestedAtUtc < before && r.RequestedAtUtc >= from)
                    .OrderByDescending(r => r.RequestedAtUtc).Take(limit)
                    .Select(r => new { r.Id, r.RequestedAtUtc, r.Modality, r.BodyPart, r.ClinicalIndication, r.Status, r.RequestedByUser.FirstName, r.RequestedByUser.LastName, r.RequestedByUser.Username })
                    .ToListAsync(cancellationToken))
                .Select(r => new TimelineEvent(r.RequestedAtUtc, TimelineEventType.Imaging, $"Imaging request: {r.Modality} {r.BodyPart}".TrimEnd(),
                    r.ClinicalIndication, r.Status, PersonName.Of(r.FirstName, r.LastName, r.Username), r.Id)));
            events.AddRange((await dbContext.ImagingReports.AsNoTracking()
                    .Where(r => r.Request.PatientId == patientId && r.ReportedAtUtc < before && r.ReportedAtUtc >= from)
                    .OrderByDescending(r => r.ReportedAtUtc).Take(limit)
                    .Select(r => new { r.RequestId, r.ReportedAtUtc, r.Request.Modality, r.Request.BodyPart, r.Impression, r.Request.ReviewedAtUtc, r.RadiologyUser.FirstName, r.RadiologyUser.LastName, r.RadiologyUser.Username })
                    .ToListAsync(cancellationToken))
                .Select(r => new TimelineEvent(r.ReportedAtUtc, TimelineEventType.Imaging, $"Imaging report: {r.Modality} {r.BodyPart}".TrimEnd(),
                    r.Impression, r.ReviewedAtUtc is null ? "Awaiting review" : "Reviewed", PersonName.Of(r.FirstName, r.LastName, r.Username), r.RequestId)));
        }

        if (Wants(TimelineEventType.Prescription))
            events.AddRange((await dbContext.Prescriptions.AsNoTracking()
                    .Where(p => p.PatientId == patientId && p.PrescribedAtUtc < before && p.PrescribedAtUtc >= from)
                    .OrderByDescending(p => p.PrescribedAtUtc).Take(limit)
                    .Select(p => new { p.Id, p.PrescribedAtUtc, p.Medication.GenericName, p.Medication.Strength, p.Dose, p.Frequency, p.DurationDays, p.Status, p.PrescribedByUser.FirstName, p.PrescribedByUser.LastName, p.PrescribedByUser.Username })
                    .ToListAsync(cancellationToken))
                .Select(p => new TimelineEvent(p.PrescribedAtUtc, TimelineEventType.Prescription, $"Prescription: {p.GenericName} {p.Strength}".TrimEnd(),
                    Join(p.Dose, p.Frequency, p.DurationDays is { } days ? $"{days} days" : null), p.Status, PersonName.Of(p.FirstName, p.LastName, p.Username), p.Id)));

        if (Wants(TimelineEventType.Billing))
        {
            // Drafts are not a bill yet.
            events.AddRange((await dbContext.Invoices.AsNoTracking()
                    .Where(i => i.PatientId == patientId && i.Status != InvoiceStatus.Draft && i.CreatedAtUtc < before && i.CreatedAtUtc >= from)
                    .OrderByDescending(i => i.CreatedAtUtc).Take(limit)
                    .Select(i => new { i.Id, i.CreatedAtUtc, i.InvoiceNumber, i.TotalAmount, i.Status })
                    .ToListAsync(cancellationToken))
                .Select(i => new TimelineEvent(i.CreatedAtUtc, TimelineEventType.Billing, $"Invoice {i.InvoiceNumber}", $"Total {hospital.Money(i.TotalAmount)}", i.Status, null, i.Id)));
            events.AddRange((await dbContext.Payments.AsNoTracking()
                    .Where(p => p.Invoice.PatientId == patientId && p.PaidAtUtc < before && p.PaidAtUtc >= from)
                    .OrderByDescending(p => p.PaidAtUtc).Take(limit)
                    .Select(p => new { p.InvoiceId, p.PaidAtUtc, p.Amount, p.Method, p.Invoice.InvoiceNumber })
                    .ToListAsync(cancellationToken))
                .Select(p => new TimelineEvent(p.PaidAtUtc, TimelineEventType.Billing, $"Payment for {p.InvoiceNumber}", $"{hospital.Money(p.Amount)} by {p.Method}", null, null, p.InvoiceId)));
            events.AddRange((await dbContext.PaymentAdjustments.AsNoTracking()
                    .Where(a => a.Invoice.PatientId == patientId && a.CreatedAtUtc < before && a.CreatedAtUtc >= from)
                    .OrderByDescending(a => a.CreatedAtUtc).Take(limit)
                    .Select(a => new { a.InvoiceId, a.CreatedAtUtc, a.Amount, a.Kind, a.Refund.Number, a.Invoice.InvoiceNumber })
                    .ToListAsync(cancellationToken))
                .Select(a => new TimelineEvent(a.CreatedAtUtc, TimelineEventType.Billing,
                    $"{(a.Kind switch { AdjustmentKind.Refund => "Refund", AdjustmentKind.Reversal => "Payment reversed", _ => "Refund failed" })} for {a.InvoiceNumber}",
                    $"{hospital.Money(Math.Abs(a.Amount))} · {a.Number}", null, null, a.InvoiceId)));
            events.AddRange((await dbContext.CreditNotes.AsNoTracking()
                    .Where(n => n.Invoice.PatientId == patientId && n.Status == CreditNoteStatus.Approved && n.DecidedAtUtc < before && n.DecidedAtUtc >= from)
                    .OrderByDescending(n => n.DecidedAtUtc).Take(limit)
                    .Select(n => new { n.InvoiceId, n.DecidedAtUtc, n.Amount, n.Number, n.Invoice.InvoiceNumber })
                    .ToListAsync(cancellationToken))
                .Select(n => new TimelineEvent(n.DecidedAtUtc!.Value, TimelineEventType.Billing, $"Credit note for {n.InvoiceNumber}",
                    $"{hospital.Money(n.Amount)} · {n.Number}", null, null, n.InvoiceId)));
        }

        var ordered = events.OrderByDescending(e => e.AtUtc).ToList();
        if (ordered.Count <= take) return new PatientTimeline(ordered, allowed, null);

        var last = ordered[take - 1].AtUtc;
        var page = ordered.TakeWhile(e => e.AtUtc >= last).ToList();
        return new PatientTimeline(page, allowed, page.Count < ordered.Count ? last : null);
    }

    private static string? Join(params string?[] parts) =>
        string.Join(" · ", parts.Where(p => !string.IsNullOrWhiteSpace(p))) is { Length: > 0 } text ? text : null;

    private static string? Vitals(decimal? temperature, int? heartRate, int? systolic, int? diastolic, decimal? oxygen, string? notes) => Join(
        temperature is null ? null : $"{temperature:0.#} °C",
        heartRate is null ? null : $"HR {heartRate}",
        systolic is null && diastolic is null ? null : $"BP {systolic?.ToString() ?? "–"}/{diastolic?.ToString() ?? "–"}",
        oxygen is null ? null : $"SpO₂ {oxygen:0.#}%",
        notes);
}
