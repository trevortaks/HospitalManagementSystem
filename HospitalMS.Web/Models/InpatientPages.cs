using HospitalMS.Business.Models;

namespace HospitalMS.Web.Models;

public sealed record InpatientsPage(IReadOnlyList<InpatientRow> Patients, IReadOnlyList<WardResponse> Wards, Guid? WardId, bool Mine);

public sealed record PastStaysPage(PagedResult<InpatientRow> Stays, string? Text);

/// <summary>The admission form. With an AllocationId the patient already has a bed, and only the stay is added.</summary>
public sealed record AdmitPage(
    PatientPicker Patient, IReadOnlyList<BedResponse> FreeBeds, IReadOnlyList<StaffMember> Doctors,
    Guid? BedId = null, Guid? DoctorUserId = null, string? Reason = null, string? Error = null,
    Guid? AllocationId = null, string? CurrentBed = null);

public sealed record StayPage(AdmissionResponse Stay, IReadOnlyList<MedicationChartRow> Medication, IReadOnlyList<BedResponse> FreeBeds);

/// <summary>The summary form. After a refusal it keeps what was typed and says why.</summary>
public sealed record DischargePage(AdmissionResponse Stay, DischargeSummaryRequest Form, string? Error = null);

public sealed record MedicationRoundPage(IReadOnlyList<DueDose> Doses, IReadOnlyList<WardResponse> Wards, Guid? WardId, bool CanRecord);
