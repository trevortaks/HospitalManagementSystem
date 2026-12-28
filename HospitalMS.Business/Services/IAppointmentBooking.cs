using HospitalMS.Data.Persistence.Entities;

namespace HospitalMS.Business.Services;

/// <summary>The one way an appointment gets its time, for staff and patients alike, so nobody is booked twice.</summary>
public interface IAppointmentBooking
{
    /// <summary>Checks a new or moved appointment: the doctor, type, length, texts and how far ahead it is.</summary>
    /// <exception cref="ArgumentException">Something is wrong with the request.</exception>
    Task CheckAsync(Appointment appointment, CancellationToken cancellationToken = default);

    /// <summary>
    /// Saves the tracked appointment unless the doctor or the patient is busy at that time or, with
    /// <paramref name="checkSchedule"/>, the doctor does not work then.
    /// </summary>
    /// <exception cref="InvalidOperationException">The time is not free.</exception>
    Task SaveAsync(Appointment appointment, bool byPatient = false, bool checkSchedule = true, CancellationToken cancellationToken = default);
}
