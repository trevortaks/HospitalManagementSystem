namespace HospitalMS.Data.Persistence.Entities;

/// <summary>
/// A stay in the hospital. It has one encounter, so that orders, prescriptions, diagnoses, vitals and the invoice work as
/// for any visit, and one or more bed allocations of that encounter: a new one after each transfer.
/// </summary>
public sealed class Admission
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public uint Version { get; set; }
    public Guid PatientId { get; set; }
    public Guid EncounterId { get; set; }
    public string Status { get; set; } = AdmissionStatus.Admitted;
    public string Reason { get; set; } = string.Empty;
    public DateTime AdmittedAtUtc { get; set; }
    public Guid AdmittedByUserId { get; set; }

    // The discharge summary. A doctor can prepare it during the stay.
    public string? DischargeType { get; set; }
    public string? FinalDiagnosis { get; set; }
    public string? HospitalCourse { get; set; }
    public string? ConditionAtDischarge { get; set; }
    public string? DischargeMedication { get; set; }
    public string? FollowUp { get; set; }
    public DateTime? ApprovedAtUtc { get; set; }
    public Guid? ApprovedByUserId { get; set; }

    public DateTime? LeftAtUtc { get; set; }
    public Guid? LeftRecordedByUserId { get; set; }

    public Patient Patient { get; set; } = null!;
    public ClinicalEncounter Encounter { get; set; } = null!;
    public User AdmittedByUser { get; set; } = null!;
    public User? ApprovedByUser { get; set; }
    public User? LeftRecordedByUser { get; set; }
}

public static class AdmissionStatus
{
    public const string Admitted = "Admitted";
    /// <summary>A doctor signed the summary; the patient is still in the bed.</summary>
    public const string DischargeApproved = "DischargeApproved";
    public const string Discharged = "Discharged";
}

public static class DischargeType
{
    public static readonly string[] All = ["Home", "Transferred to another hospital", "Left against medical advice", "Died"];
}

/// <summary>A note on the stay. Notes are never changed; a correction is another note.</summary>
public sealed class AdmissionNote
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AdmissionId { get; set; }
    public Admission Admission { get; set; } = null!;
    public string Kind { get; set; } = string.Empty;
    public string Text { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }
    public Guid CreatedByUserId { get; set; }
    public User CreatedByUser { get; set; } = null!;
}

public static class AdmissionNoteKind
{
    /// <summary>Written by a doctor.</summary>
    public const string WardRound = "WardRound";
    /// <summary>Written by a nurse.</summary>
    public const string Nursing = "Nursing";
}

/// <summary>
/// The times at which a prescription is given on the ward. Other times are a new row, and the old one ends, so it
/// stays visible what was due when.
/// </summary>
public sealed class MedicationSchedule
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PrescriptionId { get; set; }
    public Prescription Prescription { get; set; } = null!;
    /// <summary>In the hospital's time, for example "08:00,20:00".</summary>
    public string Times { get; set; } = string.Empty;
    public DateTime FromUtc { get; set; }
    /// <summary>Not included. Null until the times change, the prescription is stopped or the patient leaves.</summary>
    public DateTime? UntilUtc { get; set; }
    public Guid CreatedByUserId { get; set; }
    public User CreatedByUser { get; set; } = null!;
}

/// <summary>What happened with one dose. A wrong record is marked as such and the dose recorded again.</summary>
public sealed class MedicationDose
{
    /// <summary>Chosen by the form, so that sending it twice does not record two doses.</summary>
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PrescriptionId { get; set; }
    public Prescription Prescription { get; set; } = null!;
    /// <summary>Null for a dose that was not on the schedule.</summary>
    public DateTime? DueAtUtc { get; set; }
    public string Status { get; set; } = DoseStatus.Given;
    /// <summary>When it was given, or when it was refused or withheld.</summary>
    public DateTime HappenedAtUtc { get; set; }
    public string? Remark { get; set; }
    public DateTime RecordedAtUtc { get; set; }
    public Guid RecordedByUserId { get; set; }
    public User RecordedByUser { get; set; } = null!;
    public DateTime? VoidedAtUtc { get; set; }
    public Guid? VoidedByUserId { get; set; }
    public User? VoidedByUser { get; set; }
    public string? VoidReason { get; set; }
}

public static class DoseStatus
{
    public const string Given = "Given";
    public const string Refused = "Refused";
    public const string Withheld = "Withheld";
    public static readonly string[] All = [Given, Refused, Withheld];
}
