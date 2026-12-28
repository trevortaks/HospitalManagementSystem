using HospitalMS.Business;
using HospitalMS.Business.Models;
using HospitalMS.Data.Persistence.Entities;

namespace HospitalMS.Web;

public static class ViewHelpers
{
    private static readonly string[] AvatarPalette =
        ["#07385c", "#1a77a6", "#17694a", "#7a5600", "#9a3d52", "#4c5a9e"];

    public static string AvatarColor(string name)
    {
        int h = 0;
        foreach (char c in name) h = c + ((h << 5) - h);
        return AvatarPalette[Math.Abs(h) % AvatarPalette.Length];
    }

    /// <summary>An appointment status in words.</summary>
    public static string StatusLabel(string status) => status switch
    {
        AppointmentStatus.CheckedIn        => "Checked in",
        AppointmentStatus.InTriage         => "In triage",
        AppointmentStatus.WaitingForDoctor => "Waiting for doctor",
        AppointmentStatus.InProgress       => "In consultation",
        AppointmentStatus.NoShow           => "No-show",
        _                                  => status
    };

    public static string StatusClass(string status) => status switch
    {
        AppointmentStatus.Completed  => "appt-badge--completed",
        AppointmentStatus.Confirmed  => "appt-badge--confirmed",
        AppointmentStatus.InProgress => "appt-badge--inprogress",
        AppointmentStatus.Cancelled  => "appt-badge--cancelled",
        AppointmentStatus.NoShow     => "appt-badge--noshow",
        AppointmentStatus.CheckedIn or AppointmentStatus.InTriage or AppointmentStatus.WaitingForDoctor => "appt-badge--arrived",
        _                            => "appt-badge--scheduled"
    };

    private static readonly (string Target, string Label)[] StatusActions =
    [
        (AppointmentStatus.InProgress, "Start Consultation"),
        (AppointmentStatus.Confirmed, "Confirm"),
        (AppointmentStatus.CheckedIn, "Check In"),
        (AppointmentStatus.InTriage, "Start Triage"),
        (AppointmentStatus.WaitingForDoctor, "Ready for Doctor"),
        (AppointmentStatus.Completed, "Mark Completed"),
        (AppointmentStatus.NoShow, "Mark No-Show"),
        (AppointmentStatus.Scheduled, "Revert to Scheduled")
    ];

    /// <summary>What someone with this role can do next with an appointment; the API applies the same rules.</summary>
    public static IEnumerable<(string Target, string Label)> NextStatuses(AppointmentResponse appointment, string role, HospitalTime time)
    {
        var status = appointment.Status;
        if (status == AppointmentStatus.InProgress && AppointmentTransitions.MaySet(role, status))
            yield return (status, "Open Consultation");
        foreach (var (target, label) in StatusActions)
        {
            if (AppointmentTransitions.CanMove(status, target) && AppointmentTransitions.MaySet(role, target)
                && AppointmentTransitions.TooEarlyFor(target, appointment.ScheduledAtUtc, time) is null)
                yield return (target, status == AppointmentStatus.CheckedIn && target == AppointmentStatus.Confirmed ? "Undo Check-In" : label);
        }
    }
}
