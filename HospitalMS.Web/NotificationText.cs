using HospitalMS.Business.Models;
using HospitalMS.Common.Constants;
using HospitalMS.Common.Time;
using HospitalMS.Data.Persistence.Entities;

namespace HospitalMS.Web;

/// <summary>What a notification says and where it leads. The words name no patient; the page behind it shows what its reader may see.</summary>
public static class NotificationText
{
    /// <summary>The address is null when the reader has no page about it.</summary>
    public static (string Text, string? Url) Show(NotificationResponse n, string? role, HospitalClock clock)
    {
        var patient = role == UserRoles.Patient;
        var at = n.AboutUtc is { } about ? clock.ToLocal(about).ToString($"ddd {clock.DateTimeFormat}") : "";
        var decided = n.Outcome == NotificationOutcome.Approved ? "approved" : "declined";
        var appointment = patient ? "/portal/appointments" : $"/appointments/{n.SubjectId}";
        return n.Kind switch
        {
            NotificationKind.AppointmentBooked => (patient ? $"Your appointment is booked: {at}" : $"New appointment with you: {at}", appointment),
            NotificationKind.AppointmentMoved => (patient ? $"Your appointment has changed. It is now {at}" : $"An appointment with you has changed. It is now {at}", appointment),
            NotificationKind.AppointmentCancelled => (patient ? $"Your appointment is cancelled: {at}" : $"No longer in your schedule: the appointment of {at}", appointment),
            NotificationKind.AppointmentReminder => ($"Your appointment is soon: {at}", appointment),
            NotificationKind.LinkApproved => ("You are connected to your patient record", "/portal"),
            NotificationKind.LinkRefused => ("Your request to see your patient record was refused", "/portal/link"),
            NotificationKind.LinkRemoved => ("You are no longer connected to a patient record", "/portal/link"),
            NotificationKind.LinkRequested => ("Someone asks to see their patient record", "/patient-links"),
            NotificationKind.StockShortage => ("The stock count is wrong: more was given out than was there", "/inventory/checks"),
            NotificationKind.LeaveDecided => ($"Your leave request was {decided}", role is UserRoles.Admin or UserRoles.HRManager ? "/hr/leave" : null),
            NotificationKind.RefundDecided => ($"A refund you asked for was {decided}", $"/finance/refunds/{n.SubjectId}"),
            NotificationKind.CreditNoteDecided => ($"A credit note you asked for was {decided}", $"/finance/credit-notes/{n.SubjectId}"),
            _ => (ViewHelpers.Words(n.Kind), null)
        };
    }

    /// <summary>For the page where people choose.</summary>
    public static string Choice(string kind, string? role) => kind switch
    {
        NotificationKind.AppointmentBooked => role == UserRoles.Patient ? "An appointment is booked for me" : "New appointments with me",
        NotificationKind.AppointmentMoved => role == UserRoles.Patient ? "My appointment changes" : "Changed appointments",
        NotificationKind.AppointmentCancelled => role == UserRoles.Patient ? "My appointment is cancelled" : "Cancelled appointments",
        NotificationKind.AppointmentReminder => "My appointment is soon",
        NotificationKind.LinkApproved => "My request to see my patient record is approved",
        NotificationKind.LinkRefused => "My request to see my patient record is refused",
        NotificationKind.LinkRemoved => "My connection to my patient record ends",
        NotificationKind.LinkRequested => "Someone asks to see their patient record",
        NotificationKind.StockShortage => "More medicine was given out than was counted",
        NotificationKind.LeaveDecided => "My leave request is decided",
        NotificationKind.RefundDecided => "A refund I asked for is decided",
        NotificationKind.CreditNoteDecided => "A credit note I asked for is decided",
        _ => ViewHelpers.Words(kind)
    };

    /// <summary>For Admins: the kinds of emails and text messages.</summary>
    public static string Message(string kind) => kind switch
    {
        NotificationKind.AppointmentBooked => "Appointment booked",
        NotificationKind.AppointmentMoved => "Appointment changed",
        NotificationKind.LinkApproved => "Patient record connected",
        NotificationKind.LinkRefused => "Patient record request refused",
        AccountMessageKind.PasswordReset => "Link for a new password",
        AccountMessageKind.EmailVerification => "Link to confirm an email address",
        _ => ViewHelpers.Words(kind)
    };

    public static string Channel(string channel) => channel == MessageChannel.Sms ? "Text message" : "Email";
}
