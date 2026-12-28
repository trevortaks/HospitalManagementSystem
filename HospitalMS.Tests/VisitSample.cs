using HospitalMS.Common.Constants;
using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;

namespace HospitalMS.Tests;

/// <summary>One complete visit on one day, and a second patient whose records must never show up in it.</summary>
public sealed class VisitSample
{
    public static readonly DateTime Now = new(2027, 1, 4, 9, 0, 0, DateTimeKind.Utc);

    public User Doctor { get; } = TestFixtures.CreateUser(role: UserRoles.Doctor);
    public User Account { get; } = TestFixtures.CreateUser(role: UserRoles.Patient);
    public User OtherAccount { get; } = TestFixtures.CreateUser(role: UserRoles.Patient);
    public Patient Patient { get; } = TestFixtures.CreatePatient(firstName: "Jane");
    public Patient Other { get; } = TestFixtures.CreatePatient(firstName: "Other");
    public Appointment Visit { get; }
    public Appointment OtherVisit { get; }
    public ClinicalEncounter Encounter { get; }
    public LabOrder Resulted { get; }
    public LabOrder Ordered { get; }
    public ImagingRequest Reported { get; }

    public VisitSample()
    {
        (Account.LinkedPatientId, OtherAccount.LinkedPatientId) = (Patient.Id, Other.Id);
        Visit = TestFixtures.CreateAppointment(patientId: Patient.Id, doctorUserId: Doctor.Id, status: AppointmentStatus.InProgress);
        (Visit.ScheduledAtUtc, Visit.ArrivedAtUtc, Visit.QueueNumber, Visit.Notes) = (Now, Now.AddMinutes(-10), 1, "Private staff note");
        OtherVisit = TestFixtures.CreateAppointment(patientId: Other.Id, doctorUserId: Doctor.Id);
        OtherVisit.ScheduledAtUtc = Now.AddHours(1);
        Encounter = TestFixtures.CreateEncounter(patientId: Patient.Id, attendingDoctorId: Doctor.Id, appointmentId: Visit.Id);
        (Encounter.StartedAtUtc, Encounter.Assessment) = (Now.AddMinutes(5), "Tension headache");
        var panel = TestFixtures.CreateLabOrderPanel(code: $"P{Guid.NewGuid():N}"[..12]);
        Panel = panel;
        Resulted = TestFixtures.CreateLabOrder(encounterId: Encounter.Id, patientId: Patient.Id, orderedByUserId: Doctor.Id, panelId: panel.Id, status: LabOrderStatus.Resulted);
        (Resulted.OrderedAtUtc, Resulted.ResultedAtUtc) = (Now.AddMinutes(10), Now.AddMinutes(40));
        Ordered = TestFixtures.CreateLabOrder(encounterId: Encounter.Id, patientId: Patient.Id, orderedByUserId: Doctor.Id, panelId: panel.Id);
        Ordered.OrderedAtUtc = Now.AddMinutes(11);
        Reported = TestFixtures.CreateImagingRequest(encounterId: Encounter.Id, patientId: Patient.Id, requestedByUserId: Doctor.Id, status: ImagingRequestStatus.Reported);
        Reported.RequestedAtUtc = Now.AddMinutes(12);
    }

    private LabOrderPanel Panel { get; }

    public async Task SaveAsync(HospitalDbContext context)
    {
        var medication = TestFixtures.CreateMedication();
        var prescription = TestFixtures.CreatePrescription(encounterId: Encounter.Id, patientId: Patient.Id, prescribedByUserId: Doctor.Id, medicationId: medication.Id);
        prescription.PrescribedAtUtc = Now.AddMinutes(15);
        var report = TestFixtures.CreateImagingReport(requestId: Reported.Id, radiologyUserId: Doctor.Id);
        report.ReportedAtUtc = Now.AddMinutes(50);
        var invoice = TestFixtures.CreateInvoice(patientId: Patient.Id, createdByUserId: Doctor.Id, status: InvoiceStatus.Issued, totalAmount: 50);
        invoice.CreatedAtUtc = Now.AddMinutes(55);
        var draft = TestFixtures.CreateInvoice(patientId: Patient.Id, createdByUserId: Doctor.Id, totalAmount: 60);

        context.AddRange(Patient, Other, medication, Panel);
        await context.SaveChangesAsync();
        context.AddRange(Doctor, Account, OtherAccount);
        await context.SaveChangesAsync();
        context.AddRange(Visit, OtherVisit);
        await context.SaveChangesAsync();
        context.AddRange(
            Encounter,
            new AppointmentVitals { AppointmentId = Visit.Id, RecordedByUserId = Doctor.Id, RecordedAtUtc = Now.AddMinutes(-5), HeartRateBpm = 72 },
            new AppointmentStatusChange { AppointmentId = Visit.Id, FromStatus = AppointmentStatus.CheckedIn, ToStatus = AppointmentStatus.InProgress, ChangedAtUtc = Now.AddMinutes(5), ChangedByUserId = Doctor.Id });
        await context.SaveChangesAsync();
        context.AddRange(
            Resulted, Ordered, Reported, prescription, invoice, draft,
            new Diagnosis { EncounterId = Encounter.Id, IcdCode = "G44.2", Description = "Tension-type headache", CreatedAtUtc = Now.AddMinutes(14) });
        await context.SaveChangesAsync();
        context.AddRange(
            report, TestFixtures.CreateLabResult(orderId: Resulted.Id, recordedByUserId: Doctor.Id, flag: LabResultFlag.Low),
            new Payment { InvoiceId = invoice.Id, RecordedByUserId = Doctor.Id, Amount = 50, PaidAtUtc = Now.AddMinutes(58) });
        await context.SaveChangesAsync();
    }
}
