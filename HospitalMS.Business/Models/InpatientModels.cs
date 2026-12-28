namespace HospitalMS.Business.Models;

/// <param name="DoctorUserId">The doctor in charge. Left out by a doctor who admits a patient themselves.</param>
public sealed record AdmitPatientRequest(Guid PatientId, Guid BedId, Guid? DoctorUserId, string Reason);

/// <summary>Adds the stay of a patient who was put in a bed before stays were recorded.</summary>
public sealed record RegisterStayRequest(Guid? DoctorUserId, string Reason);

public sealed record TransferPatientRequest(Guid BedId, string? Reason);

public sealed record AddAdmissionNoteRequest(string Text);

/// <param name="Approve">Signs the summary and approves the discharge; otherwise it is kept as a draft.</param>
/// <param name="Version">The version the form showed, so that nobody's text is overwritten unseen.</param>
public sealed record DischargeSummaryRequest(
    string? DischargeType, string? FinalDiagnosis, string? HospitalCourse, string? ConditionAtDischarge,
    string? DischargeMedication, string? FollowUp, uint Version, bool Approve);

/// <summary>A row of the list of inpatients. Without an AdmissionId the patient has a bed but the stay still has to be registered.</summary>
public sealed record InpatientRow(
    Guid? AdmissionId, Guid AllocationId, Guid PatientId, string PatientName, string PatientMrn, string WardName, string BedNumber,
    DateTime AdmittedAtUtc, string? DoctorName, string? Reason, string? Status, DateTime? LastWardRoundAtUtc, int DosesOverdue);

public sealed record StayBed(string WardName, string BedNumber, DateTime FromUtc, DateTime? UntilUtc, string? Reason);

public sealed record AdmissionNoteResponse(Guid Id, string Kind, string Text, DateTime CreatedAtUtc, string CreatedByName);

/// <param name="Drafts">On draft invoices, which accounts still have to issue.</param>
/// <param name="Unpaid">Still to be paid on issued invoices.</param>
public sealed record StayBill(decimal Drafts, decimal Unpaid);

public sealed record AdmissionResponse(
    Guid Id, uint Version, Guid PatientId, string PatientName, string PatientMrn, DateTime DateOfBirth, string? Gender, string? Allergies,
    Guid EncounterId, Guid DoctorUserId, string DoctorName, string Status, string Reason, DateTime AdmittedAtUtc, string AdmittedByName,
    string? DischargeType, string? FinalDiagnosis, string? HospitalCourse, string? ConditionAtDischarge, string? DischargeMedication, string? FollowUp,
    DateTime? ApprovedAtUtc, string? ApprovedByName, DateTime? LeftAtUtc, string? LeftRecordedByName,
    int Nights, IReadOnlyList<StayBed> Beds, IReadOnlyList<AdmissionNoteResponse> Notes, StayBill Bill,
    IReadOnlyList<DiagnosisResponse> Diagnoses);

/// <param name="Times">In the hospital's time, as "08:00". Empty to stop giving it.</param>
/// <param name="Previous">What the form showed, joined by commas.</param>
public sealed record SetMedicationTimesRequest(IReadOnlyList<string> Times, string? Previous);

/// <param name="Id">A new id made by the form; sending the same one twice records one dose.</param>
/// <param name="DueAtUtc">Null for a dose that was not on the schedule.</param>
/// <param name="HappenedAtUtc">Null for now.</param>
public sealed record RecordDoseRequest(Guid Id, DateTime? DueAtUtc, string Status, DateTime? HappenedAtUtc, string? Remark);

public sealed record VoidDoseRequest(string Reason);

public sealed record DoseResponse(
    Guid Id, DateTime? DueAtUtc, string Status, DateTime HappenedAtUtc, string? Remark, string RecordedByName,
    DateTime? VoidedAtUtc, string? VoidedByName, string? VoidReason);

/// <summary>One prescription of the stay with its times and doses.</summary>
/// <param name="Times">Null while no times are set or after it was stopped.</param>
/// <param name="Due">Doses that nobody has recorded, up to twelve hours ahead.</param>
public sealed record MedicationChartRow(
    Guid PrescriptionId, string Medication, string Dose, string Frequency, int? DurationDays, string? Instructions, string Status,
    string? Times, IReadOnlyList<DateTime> Due, IReadOnlyList<DoseResponse> Doses);

/// <summary>A dose to give, for the round through a ward.</summary>
public sealed record DueDose(
    Guid AdmissionId, Guid PrescriptionId, string PatientName, string PatientMrn, string? Allergies, string WardName, string BedNumber,
    string Medication, string Dose, string? Instructions, DateTime DueAtUtc);
