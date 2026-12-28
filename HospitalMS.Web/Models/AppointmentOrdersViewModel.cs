using HospitalMS.Business.Models;

namespace HospitalMS.Web.Models;

public sealed class AppointmentOrdersViewModel
{
    public required AppointmentResponse Appointment { get; init; }
    public PatientResponse? Patient { get; init; }

    /// <summary>The open encounter the notes are written to; null when none has been opened, or it is closed.</summary>
    public EncounterResponse? Encounter { get; init; }
    public IReadOnlyList<LabOrderPanelResponse> Panels { get; init; } = [];
    public IReadOnlyList<MedicationResponse> Medications { get; init; } = [];
    public IReadOnlyList<LabOrderResponse> LabOrders { get; init; } = [];
    public IReadOnlyList<ImagingRequestResponse> ImagingRequests { get; init; } = [];
    public IReadOnlyList<PrescriptionResponse> Prescriptions { get; init; } = [];
}
