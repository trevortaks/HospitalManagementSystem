using HospitalMS.Business.Models;
using HospitalMS.Data.Persistence.Entities;

namespace HospitalMS.Business;

/// <summary>
/// Puts an appointment into an outside calendar. Those calendars are not covered by this system's
/// access rules, so entries carry the patient's initials only: no name, MRN, reason or notes.
/// </summary>
public static class AppointmentCalendar
{
    private const string UtcFormat = "yyyyMMdd'T'HHmmss'Z'";

    public static string Title(AppointmentResponse a)
    {
        var initials = string.Concat(a.PatientName
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(word => $"{char.ToUpperInvariant(word[0])}."));
        return $"{a.Type} appointment ({initials})";
    }

    public static string GoogleUrl(AppointmentResponse a) =>
        "https://calendar.google.com/calendar/render?action=TEMPLATE"
        + $"&text={Uri.EscapeDataString(Title(a))}"
        + $"&dates={a.ScheduledAtUtc.ToString(UtcFormat)}/{a.EndsAtUtc.ToString(UtcFormat)}";

    public static string OutlookUrl(AppointmentResponse a) =>
        "https://outlook.office.com/calendar/0/deeplink/compose?path=%2Fcalendar%2Faction%2Fcompose&rru=addevent"
        + $"&subject={Uri.EscapeDataString(Title(a))}"
        + $"&startdt={Uri.EscapeDataString(a.ScheduledAtUtc.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'"))}"
        + $"&enddt={Uri.EscapeDataString(a.EndsAtUtc.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'"))}";

    /// <summary>One appointment as an iCalendar (RFC 5545) file, to import once.</summary>
    public static string ToIcs(AppointmentResponse a) => Calendar([], [a]);

    /// <summary>Appointments as a calendar to subscribe to. An appointment that is left out disappears from the subscriber.</summary>
    public static string ToFeed(IEnumerable<AppointmentResponse> appointments) => Calendar(
        [
            "X-WR-CALNAME:HospitalMS appointments",
            "REFRESH-INTERVAL;VALUE=DURATION:PT1H",
            "X-PUBLISHED-TTL:PT1H"
        ],
        appointments);

    private static string Calendar(string[] properties, IEnumerable<AppointmentResponse> appointments)
    {
        string[] lines =
        [
            "BEGIN:VCALENDAR",
            "VERSION:2.0",
            "PRODID:-//HospitalMS//Appointments//EN",
            "METHOD:PUBLISH",
            .. properties,
            .. appointments.SelectMany(Event),
            "END:VCALENDAR"
        ];
        return string.Concat(lines.Select(line => line + "\r\n"));
    }

    /// <summary>UID is stable and SEQUENCE grows, so a calendar updates the entry it already has.</summary>
    private static string[] Event(AppointmentResponse a)
    {
        var changedAt = a.UpdatedAtUtc ?? a.CreatedAtUtc;
        return
        [
            "BEGIN:VEVENT",
            $"UID:{a.Id}@hospitalms",
            $"DTSTAMP:{changedAt.ToString(UtcFormat)}",
            $"SEQUENCE:{(int)Math.Max(0, (changedAt - a.CreatedAtUtc).TotalSeconds)}",
            $"DTSTART:{a.ScheduledAtUtc.ToString(UtcFormat)}",
            $"DTEND:{a.EndsAtUtc.ToString(UtcFormat)}",
            $"SUMMARY:{Escape(Title(a))}",
            $"STATUS:{(a.Status == AppointmentStatus.Cancelled ? "CANCELLED" : "CONFIRMED")}",
            "END:VEVENT"
        ];
    }

    private static string Escape(string text) => text
        .Replace("\\", "\\\\").Replace(";", "\\;").Replace(",", "\\,").Replace("\r", "").Replace("\n", "\\n");
}
