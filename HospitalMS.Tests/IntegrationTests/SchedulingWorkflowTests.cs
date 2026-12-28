using System.Net;
using System.Text.Json;
using HospitalMS.Business;
using HospitalMS.Common.Constants;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace HospitalMS.Tests.IntegrationTests;

/// <summary>Scheduling through the pages, for a hospital two hours ahead of UTC.</summary>
public sealed class SchedulingWorkflowTests : WorkflowTestBase
{
    private static readonly HospitalTime Time = HospitalTime.FromId("Africa/Harare");
    private static readonly DateOnly Day = Time.Today.AddDays(7);

    protected override string TimeZone => Time.ZoneId;

    private static string On(DateOnly day, string time) => $"{day:yyyy-MM-dd}T{time}";
    private static DateTime Utc(string time) => Time.ToUtc(DateTime.Parse(On(Day, time)));

    private static (string, string)[] Hours(params (string Start, string End)[] shifts) =>
    [
        .. shifts.SelectMany((s, i) => new[]
        {
            ($"shifts[{i}].Day", Day.DayOfWeek.ToString()), ($"shifts[{i}].Start", s.Start), ($"shifts[{i}].End", s.End)
        })
    ];

    private static (string, string)[] Booking(Guid patientId, Guid doctorId, string start, string end) =>
    [
        ("PatientId", patientId.ToString()), ("DoctorUserId", doctorId.ToString()),
        ("StartsAt", On(Day, start)), ("EndsAt", On(Day, end)), ("Type", "General")
    ];

    private static async Task<string[]> FreeTimesAsync(PageBrowser browser, string page, Guid doctorId, int minutes = 60)
    {
        using var json = JsonDocument.Parse(await browser.OpenAsync($"{page}/free-times?doctorId={doctorId}&date={Day:yyyy-MM-dd}&durationMinutes={minutes}"));
        return [.. json.RootElement.GetProperty("times").EnumerateArray().Select(t => t.GetProperty("hospital").GetString()!).Where(t => t.StartsWith(On(Day, "")))];
    }

    [PostgresFact]
    public async Task HoursAndTimeOff_DecideWhatStaffAndPatientsCanBook()
    {
        var doctor = await AddStaffAsync("dr.banda", UserRoles.Doctor);
        await AddStaffAsync("clerk", UserRoles.Receptionist);
        var john = await AddAsync(TestFixtures.CreatePatient(firstName: "John"));
        var (_, jane) = await AddPatientAccountAsync("jane", "Jane");
        var schedule = $"/doctors/{doctor.Id}/schedule";

        var banda = await SignInAsync("dr.banda");
        var page = await banda.SubmitAsync(schedule, $"{schedule}/hours", Hours(("08:00", "12:00"), ("11:00", "14:00")));
        Assert.Contains("Two shifts overlap", page);
        Assert.Contains("value=\"11:00\"", page); // what was typed is kept
        Assert.Contains("Working hours saved", await banda.SubmitAsync(schedule, $"{schedule}/hours", Hours(("08:00", "12:00"), ("", ""))));
        page = await banda.SubmitAsync(schedule, $"{schedule}/time-off",
            ("startsAt", On(Day, "09:00")), ("endsAt", On(Day, "10:00")), ("reason", "Staff meeting"));
        Assert.Contains("Staff meeting", page);

        // The clerk sees the hours but cannot change them, books a free time, and is refused the others.
        var clerk = await SignInAsync("clerk");
        page = await clerk.OpenAsync(schedule);
        Assert.Contains("value=\"08:00\"", page);
        Assert.DoesNotContain("Save Hours", page);
        Assert.Equal([On(Day, "08:00"), On(Day, "10:00"), On(Day, "11:00")], await FreeTimesAsync(clerk, "/appointments", doctor.Id));
        Assert.Contains("does not work", await clerk.SubmitAsync("/appointments/create", "/appointments/create", Booking(john.Id, doctor.Id, "13:00", "13:30")));
        Assert.Contains("is away", await clerk.SubmitAsync("/appointments/create", "/appointments/create", Booking(john.Id, doctor.Id, "09:30", "10:30")));
        Assert.Contains("Appointment scheduled", await clerk.SubmitAsync("/appointments/create", "/appointments/create", Booking(john.Id, doctor.Id, "10:00", "11:00")));
        Assert.Equal(Utc("10:00"), (await SingleAppointmentAsync()).ScheduledAtUtc);

        // The patient sees what is left, without why, and cannot take John's time.
        Assert.Equal([On(Day, "08:00"), On(Day, "11:00")], await FreeTimesAsync(jane, "/portal", doctor.Id));
        (string, string)[] Request(string time) =>
            [("DoctorUserId", doctor.Id.ToString()), ("ScheduledAtUtc", Iso(Utc(time))), ("DurationMinutes", "60"), ("Type", "General")];
        Assert.Contains("doctor is not free", await jane.SubmitAsync("/portal/appointments", "/portal/book-appointment", Request("10:30")));
        Assert.Contains("requested successfully", await jane.SubmitAsync("/portal/appointments", "/portal/book-appointment", Request("08:00")));
        Assert.NotEqual(HttpStatusCode.OK, await jane.StatusAsync(schedule));
        Assert.NotEqual(HttpStatusCode.OK, await jane.StatusAsync($"/appointments/free-times?doctorId={doctor.Id}&date={Day:yyyy-MM-dd}&durationMinutes=60"));

        // The calendar shows both visits, the free time and the zone; shorter hours show what has to move.
        page = await clerk.OpenAsync($"/appointments/calendar?doctorUserId={doctor.Id}&from={Day:yyyy-MM-dd}");
        foreach (var text in new[] { "John Doe", "Jane Doe", "10:00–11:00", "Africa/Harare", $"startsAt={On(Day, "11:00").Replace(":", "%3A")}" })
            Assert.Contains(text, page);
        page = await banda.SubmitAsync(schedule, $"{schedule}/hours", Hours(("08:00", "10:30")));
        Assert.Contains("Appointments to move (1)", page);
        Assert.Contains("1 booked appointment is", await clerk.OpenAsync($"/appointments/calendar?doctorUserId={doctor.Id}"));
    }

    [PostgresFact]
    public async Task ADoctor_CannotChangeAnotherDoctorsSchedule()
    {
        var doctor = await AddStaffAsync("dr.banda", UserRoles.Doctor);
        var other = await AddStaffAsync("dr.moyo", UserRoles.Doctor);
        await AddStaffAsync("clerk", UserRoles.Receptionist);
        foreach (var name in new[] { "dr.moyo", "clerk" })
        {
            var browser = await SignInAsync(name);
            Assert.DoesNotContain("Save Hours", await browser.OpenAsync($"/doctors/{doctor.Id}/schedule"));
            var page = await browser.SubmitAsync("/appointments", $"/doctors/{doctor.Id}/schedule/hours", Hours(("08:00", "12:00")));
            Assert.Contains("You don't have permission", page);
        }
        await using var context = _database.CreateContext();
        Assert.Empty(await context.DoctorWorkingHours.ToListAsync());
        Assert.NotEqual(doctor.Id, other.Id);
    }

    [PostgresFact]
    public async Task AVisit_GoesFromTheFrontDesk_ToTheNurse_ToTheDoctor()
    {
        var doctor = await AddStaffAsync("dr.banda", UserRoles.Doctor);
        await AddStaffAsync("clerk", UserRoles.Receptionist);
        await AddStaffAsync("nurse", UserRoles.Nurse);
        var appointment = TestFixtures.CreateAppointment(patientId: (await AddAsync(TestFixtures.CreatePatient())).Id, doctorUserId: doctor.Id);
        appointment.ScheduledAtUtc = DateTime.UtcNow;
        await AddAsync(appointment);
        var url = $"/appointments/{appointment.Id}";
        async Task<string> StatusAsync() => (await SingleAppointmentAsync()).Status;

        var clerk = await SignInAsync("clerk");
        Assert.Contains("Check In", await clerk.OpenAsync("/appointments"));
        Assert.Contains("marked checked in", await clerk.SubmitAsync("/appointments", $"{url}/status", ("status", "CheckedIn")));
        Assert.Contains("You don't have permission", await clerk.SubmitAsync("/appointments", $"{url}/status", ("status", "InProgress")));
        Assert.Equal(AppointmentStatus.CheckedIn, await StatusAsync());

        // The time is fixed once the patient is here.
        Assert.Contains("can no longer change", await clerk.OpenAsync($"{url}/edit"));

        var nurse = await SignInAsync("nurse");
        Assert.Contains("Start Triage", await nurse.OpenAsync("/dashboard"));
        Assert.Contains("In triage", await nurse.SubmitAsync("/dashboard", $"{url}/status", ("status", "InTriage"), ("returnUrl", "/dashboard")));
        await nurse.SubmitAsync("/dashboard", $"{url}/vitals", ("HeartRateBpm", "72"), ("returnUrl", "/dashboard"));
        Assert.Equal(AppointmentStatus.WaitingForDoctor, await StatusAsync());

        var banda = await SignInAsync("dr.banda");
        Assert.Contains("Waiting for doctor", await banda.OpenAsync("/dashboard"));
        Assert.Contains("Consultation Notes", await banda.SubmitAsync("/dashboard", $"{url}/status", ("status", "InProgress")));
        await banda.SubmitAsync("/dashboard", $"{url}/status", ("status", "Completed"));
        Assert.Equal(AppointmentStatus.Completed, await StatusAsync());

        // Nothing brings it back, and the page says so.
        Assert.Contains("already over", await clerk.SubmitAsync("/appointments", $"{url}/cancel", ("reason", "x")));
        Assert.Equal(AppointmentStatus.Completed, await StatusAsync());
        await using var context = _database.CreateContext();
        Assert.True((await context.ClinicalEncounters.SingleAsync()).IsClosed);
    }
}
