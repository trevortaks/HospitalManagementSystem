using HospitalMS.Business.Models;

namespace HospitalMS.Business.Services;

public interface IEncounterService
{
    /// <param name="doctorId">Only what this doctor attends.</param>
    Task<PagedResult<EncounterResponse>> SearchAsync(ListQuery list, Guid? doctorId = null, CancellationToken cancellationToken = default);
    /// <summary>How many different patients a doctor has had an encounter with.</summary>
    Task<int> CountPatientsSeenAsync(Guid doctorId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<EncounterResponse>> GetAllAsync(Guid? patientId = null, bool? isClosed = null, Guid? attendingDoctorId = null, Guid? appointmentId = null, CancellationToken cancellationToken = default);
    /// <summary>A patient's encounters for a pick list: open ones first, then newest first.</summary>
    Task<IReadOnlyList<EncounterChoice>> GetChoicesAsync(Guid patientId, CancellationToken cancellationToken = default);
    Task<EncounterResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<EncounterResponse> CreateAsync(CreateEncounterRequest request, CancellationToken cancellationToken = default);

    /// <summary>The appointment's open encounter, started from the appointment when there is none yet.</summary>
    Task<EncounterResponse> OpenForAppointmentAsync(Guid appointmentId, CancellationToken cancellationToken = default);
    Task<EncounterResponse> UpdateAsync(Guid id, UpdateEncounterRequest request, CancellationToken cancellationToken = default);

    /// <summary>Closes the encounter and marks its appointment, if any, as completed.</summary>
    Task<EncounterResponse> CloseAsync(Guid id, CancellationToken cancellationToken = default);
    Task<DiagnosisResponse> AddDiagnosisAsync(Guid encounterId, AddDiagnosisRequest request, CancellationToken cancellationToken = default);
    Task DeleteDiagnosisAsync(Guid encounterId, Guid diagnosisId, CancellationToken cancellationToken = default);
    Task<VitalsResponse> AddVitalsAsync(Guid encounterId, Guid recordedByUserId, AddVitalsRequest request, CancellationToken cancellationToken = default);
}
