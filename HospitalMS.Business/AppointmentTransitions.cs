using HospitalMS.Common.Constants;
using HospitalMS.Data.Persistence.Entities;

namespace HospitalMS.Business;

/// <summary>
/// Which status may follow which, and who may set it. A visit moves forward and may skip steps, because a small
/// clinic has no triage. Cancelling is separate: it asks for a reason and has its own endpoint.
/// </summary>
public static class AppointmentTransitions
{
    private static readonly string[] Path =
    [
        AppointmentStatus.Scheduled, AppointmentStatus.Confirmed, AppointmentStatus.CheckedIn, AppointmentStatus.InTriage,
        AppointmentStatus.WaitingForDoctor, AppointmentStatus.InProgress, AppointmentStatus.Completed
    ];

    /// <summary>The patient is not here yet, so the time can still change.</summary>
    public static bool IsBooked(string status) => status is AppointmentStatus.Scheduled or AppointmentStatus.Confirmed;

    public static bool IsFinished(string status) =>
        status is AppointmentStatus.Completed or AppointmentStatus.Cancelled or AppointmentStatus.NoShow;

    /// <summary>Why it is too early for a status, or null: nobody arrives before the day, or misses a visit before its time.</summary>
    public static string? TooEarlyFor(string status, DateTime scheduledAtUtc, HospitalTime time) => status switch
    {
        AppointmentStatus.CheckedIn or AppointmentStatus.InTriage or AppointmentStatus.WaitingForDoctor
            when time.DateOf(scheduledAtUtc) > time.Today => "A patient can only be checked in on the day of the appointment.",
        AppointmentStatus.NoShow
            when scheduledAtUtc > DateTime.UtcNow => "The appointment has not started yet, so the patient cannot have missed it.",
        _ => null
    };

    public static bool CanMove(string from, string to) => (from, to) switch
    {
        (AppointmentStatus.CheckedIn, AppointmentStatus.Confirmed) => true, // checked in by mistake
        (AppointmentStatus.NoShow, AppointmentStatus.Scheduled) => true,    // the patient came after all
        (_, AppointmentStatus.NoShow) => IsBooked(from),
        _ => Path.Contains(from) && Array.IndexOf(Path, to) > Array.IndexOf(Path, from)
    };

    public static bool MaySet(string role, string status) => status switch
    {
        AppointmentStatus.CheckedIn => role is UserRoles.Admin or UserRoles.Receptionist or UserRoles.Nurse or UserRoles.Doctor,
        AppointmentStatus.InTriage or AppointmentStatus.WaitingForDoctor => role is UserRoles.Admin or UserRoles.Nurse or UserRoles.Doctor,
        AppointmentStatus.InProgress or AppointmentStatus.Completed => role is UserRoles.Admin or UserRoles.Doctor,
        _ => role is UserRoles.Admin or UserRoles.Receptionist or UserRoles.Doctor
    };
}
