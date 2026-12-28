using HospitalMS.Business.Models;

namespace HospitalMS.Business.Services;

/// <summary>When doctors work: weekly hours, time off, and what is still free to book.</summary>
public interface IDoctorScheduleService
{
    /// <summary>Hours, current and coming time off, and appointments that no longer fit; null when there is no such doctor.</summary>
    Task<DoctorScheduleResponse?> GetAsync(Guid doctorUserId, CancellationToken cancellationToken = default);
    /// <summary>Replaces all weekly hours. Without any, the doctor can be booked at any time.</summary>
    Task SetWorkingHoursAsync(Guid doctorUserId, SetWorkingHoursRequest request, CancellationToken cancellationToken = default);
    Task<Guid> AddTimeOffAsync(Guid doctorUserId, Guid createdByUserId, AddTimeOffRequest request, CancellationToken cancellationToken = default);
    /// <summary>False when the doctor has no such time off.</summary>
    Task<bool> RemoveTimeOffAsync(Guid doctorUserId, Guid timeOffId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Free times by hospital day; null when there is no such active doctor. With a patient, times that patient is
    /// busy are left out too, except for <paramref name="movingAppointmentId"/>, that patient's appointment being moved.
    /// </summary>
    Task<DoctorAvailabilityResponse?> GetAvailabilityAsync(
        Guid doctorUserId, DateOnly from, int days, int durationMinutes,
        Guid? patientId = null, Guid? movingAppointmentId = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Why the doctor cannot be booked at a time, or null when nothing stands in the way. Other appointments are not
    /// considered here. An emergency may be outside working hours, but not during time off.
    /// </summary>
    Task<string?> FindProblemAsync(Guid doctorUserId, DateTime startUtc, DateTime endUtc, bool emergency, CancellationToken cancellationToken = default);
}
