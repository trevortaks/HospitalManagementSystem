using HospitalMS.Business;
using HospitalMS.Business.Models;

namespace HospitalMS.Tests.UnitTests;

public sealed class AppointmentCalendarTests
{
    private static readonly DateTime Created = new(2027, 1, 1, 8, 0, 0, DateTimeKind.Utc);

    private static AppointmentResponse Appointment(string status = "Scheduled", DateTime? updated = null) => new(
        Guid.Parse("11111111-1111-1111-1111-111111111111"), Guid.NewGuid(), "Jane Doe", "MRN-42", Guid.NewGuid(), "house",
        new DateTime(2027, 1, 4, 23, 45, 0, DateTimeKind.Utc), 30, status, "FollowUp",
        "Chest pain", "Private note", null, Created, updated);

    [Fact]
    public void ToIcs_HasStartAndEndInUtc()
    {
        var ics = AppointmentCalendar.ToIcs(Appointment());

        Assert.Contains("\r\nDTSTART:20270104T234500Z\r\n", ics);
        Assert.Contains("\r\nDTEND:20270105T001500Z\r\n", ics);
        Assert.Contains("\r\nUID:11111111-1111-1111-1111-111111111111@hospitalms\r\n", ics);
        Assert.EndsWith("END:VCALENDAR\r\n", ics);
    }

    [Fact]
    public void ToIcs_RaisesTheSequence_AndMarksCancellations()
    {
        var ics = AppointmentCalendar.ToIcs(Appointment("Cancelled", Created.AddMinutes(1)));

        Assert.Contains("\r\nSEQUENCE:60\r\n", ics);
        Assert.Contains("\r\nSTATUS:CANCELLED\r\n", ics);
    }

    [Fact]
    public void Links_CarryStartAndEnd()
    {
        Assert.Contains("dates=20270104T234500Z/20270105T001500Z", AppointmentCalendar.GoogleUrl(Appointment()));
        Assert.Contains("startdt=2027-01-04T23%3A45%3A00Z&enddt=2027-01-05T00%3A15%3A00Z", AppointmentCalendar.OutlookUrl(Appointment()));
    }

    [Fact]
    public void NothingSentOut_IdentifiesThePatient()
    {
        var a = Appointment();
        var sent = Uri.UnescapeDataString(AppointmentCalendar.ToIcs(a) + AppointmentCalendar.GoogleUrl(a) + AppointmentCalendar.OutlookUrl(a));

        Assert.Contains("(J.D.)", sent);
        foreach (var secret in new[] { "Jane", "Doe", "MRN-42", "Chest pain", "Private note" })
            Assert.DoesNotContain(secret, sent);
    }
}
