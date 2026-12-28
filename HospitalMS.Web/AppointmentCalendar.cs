using System.Text;
using HospitalMS.Business.Models;
using HospitalMS.Data.Persistence.Entities;

namespace HospitalMS.Web;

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

    /// <summary>An iCalendar (RFC 5545) file. UID is stable and SEQUENCE grows, so importing again updates the entry.</summary>
    public static string ToIcs(AppointmentResponse a)
    {
        var changedAt = a.UpdatedAtUtc ?? a.CreatedAtUtc;
        string[] lines =
        [
            "BEGIN:VCALENDAR",
            "VERSION:2.0",
            "PRODID:-//HospitalMS//Appointments//EN",
            "METHOD:PUBLISH",
            "BEGIN:VEVENT",
            $"UID:{a.Id}@hospitalms",
            $"DTSTAMP:{changedAt.ToString(UtcFormat)}",
            $"SEQUENCE:{(int)Math.Max(0, (changedAt - a.CreatedAtUtc).TotalSeconds)}",
            $"DTSTART:{a.ScheduledAtUtc.ToString(UtcFormat)}",
            $"DTEND:{a.EndsAtUtc.ToString(UtcFormat)}",
            $"SUMMARY:{Escape(Title(a))}",
            $"STATUS:{(a.Status == AppointmentStatus.Cancelled ? "CANCELLED" : "CONFIRMED")}",
            "END:VEVENT",
            "END:VCALENDAR"
        ];

        var ics = new StringBuilder();
        foreach (var line in lines) ics.Append(line).Append("\r\n");
        return ics.ToString();
    }

    private static string Escape(string text) => text
        .Replace("\\", "\\\\").Replace(";", "\\;").Replace(",", "\\,").Replace("\r", "").Replace("\n", "\\n");
}
