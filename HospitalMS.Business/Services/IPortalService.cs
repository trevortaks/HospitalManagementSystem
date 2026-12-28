using HospitalMS.Business.Models;

namespace HospitalMS.Business.Services;

/// <summary>
/// Everything a patient can see and do. Each call takes the signed-in user and finds the patient from the
/// account itself, so no request can name another patient. Without a linked record, results are null.
/// </summary>
public interface IPortalService
{
    Task<PortalProfileResponse?> GetProfileAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<PortalProfileResponse?> UpdateProfileAsync(Guid userId, UpdatePortalProfileRequest request, CancellationToken cancellationToken = default);
    Task<PortalDashboardResponse?> GetDashboardAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PortalAppointmentResponse>?> GetAppointmentsAsync(Guid userId, CancellationToken cancellationToken = default);
    /// <summary>Active doctors, by name. Needs no linked record.</summary>
    Task<IReadOnlyList<PortalDoctorResponse>> GetDoctorsAsync(CancellationToken cancellationToken = default);
    /// <summary>
    /// The doctor's free times on a day in hospital time, without those when the patient is busy. Null without
    /// a linked record.
    /// </summary>
    Task<AvailableDay?> GetAvailableTimesAsync(Guid userId, Guid doctorUserId, DateOnly date, int? durationMinutes, Guid? exceptAppointmentId, CancellationToken cancellationToken = default);
    /// <summary>How many free times each day has.</summary>
    Task<IReadOnlyList<AvailableDaySummary>?> GetAvailableDaysAsync(Guid userId, Guid doctorUserId, DateOnly from, int days, int? durationMinutes, Guid? exceptAppointmentId, CancellationToken cancellationToken = default);
    /// <summary>
    /// Books for the signed-in patient; null when the account has no patient record. Throws
    /// <see cref="ArgumentException"/> for bad input and <see cref="InvalidOperationException"/> when the time is taken.
    /// </summary>
    Task<Guid?> BookAppointmentAsync(Guid userId, BookPortalAppointmentRequest request, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PortalEncounterResponse>?> GetEncountersAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PortalPrescriptionResponse>?> GetPrescriptionsAsync(Guid userId, CancellationToken cancellationToken = default);
    /// <summary>Throws <see cref="KeyNotFoundException"/> unless the appointment is the patient's own.</summary>
    Task CancelAppointmentAsync(Guid userId, Guid appointmentId, string? reason, CancellationToken cancellationToken = default);
    /// <summary>Moves the patient's own appointment, with the same doctor and length. It needs confirming again.</summary>
    Task RescheduleAppointmentAsync(Guid userId, Guid appointmentId, DateTime scheduledAtUtc, CancellationToken cancellationToken = default);
    /// <summary>Records a visit to the portal; does nothing for an account without a patient record.</summary>
    Task LogSessionAsync(Guid userId, LogPortalSessionRequest request, CancellationToken cancellationToken = default);
}
