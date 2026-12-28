using HospitalMS.Business.Models;

namespace HospitalMS.Business.Services;

public interface IAppointmentService
{
    Task<IReadOnlyList<AppointmentResponse>> GetAllAsync(Guid? patientId = null, Guid? doctorUserId = null, string? status = null, DateTime? fromUtc = null, DateTime? toUtc = null, CancellationToken cancellationToken = default);
    /// <summary>One page, the latest first.</summary>
    Task<PagedResult<AppointmentResponse>> SearchAsync(AppointmentSearch search, int page, int pageSize, CancellationToken cancellationToken = default);
    /// <summary>Null when there is no such appointment.</summary>
    Task<IReadOnlyList<AppointmentStatusChangeResponse>?> GetHistoryAsync(Guid id, CancellationToken cancellationToken = default);
    Task<AppointmentResponse> RegisterWalkInAsync(RegisterWalkInRequest request, CancellationToken cancellationToken = default);
    Task<AppointmentResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<AppointmentResponse> CreateAsync(CreateAppointmentRequest request, CancellationToken cancellationToken = default);
    Task<AppointmentResponse> UpdateAsync(Guid id, UpdateAppointmentRequest request, CancellationToken cancellationToken = default);
    Task<AppointmentResponse> CancelAsync(Guid id, CancelAppointmentRequest request, CancellationToken cancellationToken = default);
    /// <summary>Follows <see cref="AppointmentLifecycle"/>, and opens or closes the encounter with the visit.</summary>
    Task<AppointmentResponse> PatchStatusAsync(Guid id, PatchAppointmentStatusRequest request, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
    Task<AppointmentVitalsResponse> RecordVitalsAsync(Guid appointmentId, Guid recordedByUserId, RecordAppointmentVitalsRequest request, CancellationToken cancellationToken = default);
    Task<AppointmentVitalsResponse?> GetVitalsAsync(Guid appointmentId, CancellationToken cancellationToken = default);
}
