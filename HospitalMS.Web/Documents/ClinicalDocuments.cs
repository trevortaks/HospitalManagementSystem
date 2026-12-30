using HospitalMS.Business.Models;
using HospitalMS.Data.Persistence.Entities;

namespace HospitalMS.Web.Documents;

/// <summary>Papers about one patient. Internal notes are not on them: what is, is what the pages of the same name show.</summary>
internal static class ClinicalDocuments
{
    private static Report For(DocumentContext x, string title, string name, string mrn, DateTime? born) =>
        new(x, title, name, $"{mrn}{(born is { } day ? $" · born {day.ToString(x.Clock.DateFormat)}" : "")}");

    private static string Moment(DocumentContext x, DateTime utc) => x.Clock.ToLocal(utc).ToString($"{x.Clock.LongDateFormat}, {x.Clock.TimeFormat}");

    public static Report LabReport(DocumentContext x, LabOrderResponse o)
    {
        var report = For(x, "Laboratory report", o.PatientName, o.PatientMrn, o.PatientDateOfBirth);
        if (o.Status != LabOrderStatus.Resulted) report.Warning($"{ViewHelpers.Words(o.Status)}: these are not the final results.");
        report.Facts(("Test", o.PanelName), ("Ordered by", o.OrderedByName), ("Ordered", Moment(x, o.OrderedAtUtc)),
            ("Sample taken", o.CollectedAtUtc is { } taken ? Moment(x, taken) : null), ("Results", o.ResultedAtUtc is { } done ? Moment(x, done) : null));

        var flagged = o.Results.Where(r => r.Flag != LabResultFlag.Normal).ToList();
        if (o.Results.Count > 0 && flagged.Count > 0)
            report.Warning($"Outside the reference: {string.Join(", ", flagged.Select(r => $"{r.AnalyteName} ({ViewHelpers.LabFlag(r.Flag).ToLowerInvariant()})"))}");
        report.Heading("Results").Table([new("Analyte", 2.4), new("Value", 1.2, true), new("Unit", 1), new("Reference", 1.4), new("Flag", 1.3)],
            o.Results.OrderBy(r => r.RecordedAtUtc).Select(r =>
            {
                var tone = r.Flag == LabResultFlag.Normal ? Tone.Plain : Tone.Bad;
                return new Row(r.AnalyteName, new(r.Value, Bold: true, Tone: tone), r.Unit ?? "—", r.ReferenceRange ?? "—", new(ViewHelpers.LabFlag(r.Flag), Bold: tone == Tone.Bad, Tone: tone));
            }), empty: "No results have been recorded yet.");
        if (o.Results.Count > 0) report.Text($"Recorded by {string.Join(", ", o.Results.Select(r => r.RecordedByName).Distinct())}");
        return o.ReviewedAtUtc is { } reviewed ? report.Text($"Reviewed by {o.ReviewedByName}, {Moment(x, reviewed)}") : report;
    }

    /// <param name="r">With its report.</param>
    public static Report ImagingReport(DocumentContext x, ImagingRequestResponse r)
    {
        var report = r.Report!;
        return For(x, "Imaging report", r.PatientName, r.PatientMrn, r.PatientDateOfBirth)
            .Facts(("Examination", $"{r.Modality} {r.BodyPart}".Trim()), ("Requested by", r.RequestedByName), ("Requested", x.LongDate(r.RequestedAtUtc)), ("Reported", Moment(x, report.ReportedAtUtc)))
            .Prose("Reason for the examination", r.ClinicalIndication).Prose("Findings", report.ReportText).Prose("Impression", report.Impression)
            .Signatures($"Reported by {report.RadiologyUserName}");
    }

    public static Report Prescription(DocumentContext x, PrescriptionResponse p)
    {
        var report = For(x, "Prescription", p.PatientName, p.PatientMrn, p.PatientDateOfBirth);
        if (p.Status != PrescriptionStatus.Active)
            report.Warning($"{p.Status}{(p.DispensedAtUtc is { } dispensed ? $" on {x.LongDate(dispensed)}" : "")} — not valid for dispensing");
        return report.Heading($"{p.MedicationGenericName} {p.Strength}".Trim() + (string.IsNullOrEmpty(p.MedicationBrandName) ? "" : $" ({p.MedicationBrandName})"))
            .Facts(("Form", p.MedicationForm), ("Route", p.RouteOfAdministration), ("Dose", p.Dose), ("Frequency", p.Frequency),
                ("Duration", p.DurationDays is { } days ? FinanceDocuments.Count(days, "day") : null), ("Prescribed", x.LongDate(p.PrescribedAtUtc)))
            .Prose("Instructions", p.Instructions)
            .Signatures($"{p.PrescribedByName} (signature)");
    }

    public static Report VisitSummary(DocumentContext x, EncounterResponse e)
    {
        var report = For(x, "Visit summary", e.PatientName, e.PatientMrn, e.PatientDateOfBirth);
        if (!e.IsClosed) report.Warning("Not finished yet — this may still change.");
        report.Facts(("Date", x.LongDate(e.StartedAtUtc)), ("Doctor", e.AttendingDoctorName));
        (string, string?)[] parts = [("Reason for the visit", e.ChiefComplaint), ("Assessment", e.Assessment), ("Treatment and plan", e.Plan), ("Follow-up", e.FollowUpNotes)];
        foreach (var (title, text) in parts) report.Prose(title, text);
        return parts.All(p => string.IsNullOrWhiteSpace(p.Item2)) ? report.Text("Nothing has been written down for this visit yet.") : report;
    }

    /// <param name="a">With an approved summary.</param>
    public static Report DischargeSummary(DocumentContext x, AdmissionResponse a)
    {
        var report = For(x, "Discharge summary", a.PatientName, a.PatientMrn, a.DateOfBirth);
        report.Facts(("Admitted", x.LongDate(a.AdmittedAtUtc)), ("Discharged", a.LeftAtUtc is { } left ? x.LongDate(left) : "Not yet left"),
            ("Kind of discharge", a.DischargeType), ("Doctor in charge", a.DoctorName));
        foreach (var (title, text) in new[]
                 {
                     ("Allergies", a.Allergies), ("Reason for the admission", a.Reason), ("Diagnosis", a.FinalDiagnosis), ("Course of the stay and treatment", a.HospitalCourse),
                     ("Condition when leaving", a.ConditionAtDischarge), ("Medication to continue", a.DischargeMedication), ("Follow-up and advice", a.FollowUp)
                 })
            report.Prose(title, text);
        return report.Signatures($"Approved by {a.ApprovedByName}, {Moment(x, a.ApprovedAtUtc!.Value)}");
    }
}
