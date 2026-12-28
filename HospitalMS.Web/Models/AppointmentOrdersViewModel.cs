using HospitalMS.Business.Models;

namespace HospitalMS.Web.Models;

public sealed class AppointmentOrdersViewModel
{
    public required AppointmentResponse Appointment { get; init; }
    public PatientResponse? Patient { get; init; }
    public IReadOnlyList<LabOrderPanelResponse> Panels { get; init; } = [];
    public IReadOnlyList<MedicationResponse> Medications { get; init; } = [];
    public IReadOnlyList<LabOrderResponse> LabOrders { get; init; } = [];
    public IReadOnlyList<ImagingRequestResponse> ImagingRequests { get; init; } = [];
    public IReadOnlyList<PrescriptionResponse> Prescriptions { get; init; } = [];
}
