using System.Net;
using HospitalMS.Common.Constants;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace HospitalMS.Tests.IntegrationTests;

/// <summary>An Admin changes the time zone while the web app and the API are running.</summary>
public sealed class TimeZoneSettingTests() : WebWorkflow("Africa/Harare")
{
    private static Task<string> SaveAsync(PageBrowser browser, string? zone, string? previous) =>
        browser.SubmitAsync("/settings", "/settings/time-zone", ("timeZone", zone ?? ""), ("previous", previous ?? ""));

    [PostgresFact]
    public async Task TheAdminsChoice_AppliesAtOnce_InBothApps_AndCanBeUndone()
    {
        var admin = await AddStaffAsync("boss", UserRoles.Admin);
        var doctor = await AddStaffAsync("dr.banda", UserRoles.Doctor);
        var record = await AddAsync(TestFixtures.CreatePatient());
        var visit = TestFixtures.CreateAppointment(patientId: record.Id, doctorUserId: doctor.Id);
        visit.ScheduledAtUtc = DateTime.UtcNow.Date.AddDays(7).AddHours(8);
        await AddAsync(visit);
        var boss = await SignInAsync("boss");
        Assert.Contains("10:00", await boss.OpenAsync($"/appointments/{visit.Id}")); // Harare is UTC+2

        Assert.Contains("Times are now shown in Asia/Kolkata.", await SaveAsync(boss, "Asia/Kolkata", null));
        var page = await boss.OpenAsync($"/appointments/{visit.Id}");
        Assert.Contains("13:30", page);
        Assert.Contains("Asia/Kolkata", page);

        // The API reads and writes in the new zone too: 09:15 there is 03:45 UTC.
        var day = DateTime.UtcNow.Date.AddDays(8);
        await boss.SubmitAsync($"/appointments/{visit.Id}/edit", $"/appointments/{visit.Id}/edit",
            ("DoctorUserId", doctor.Id.ToString()), ("StartsAt", $"{day:yyyy-MM-dd}T09:15"), ("EndsAt", $"{day:yyyy-MM-dd}T09:45"),
            ("Type", "General"), ("Zone", "Asia/Kolkata"));
        await using (var context = CreateContext())
        {
            Assert.Equal(day.AddHours(3.75), (await context.Appointments.SingleAsync()).ScheduledAtUtc);
            Assert.Contains("(Asia/Kolkata)", (await context.AppointmentStatusChanges.SingleAsync(c => c.Reason != null)).Reason);
            var audit = await context.AuditEntries.SingleAsync(a => a.EntityType == nameof(HospitalSetting));
            Assert.Equal(admin.Id, audit.PerformedByUserId);
        }

        Assert.Contains("Times are now shown in Africa/Harare.", await SaveAsync(boss, null, "Asia/Kolkata"));
        Assert.Contains("05:45", await boss.OpenAsync($"/appointments/{visit.Id}"));
    }

    [PostgresFact]
    public async Task TimesTypedBeforeTheChange_AreNotSavedInTheNewZone()
    {
        await AddStaffAsync("boss", UserRoles.Admin);
        var doctor = await AddStaffAsync("dr.banda", UserRoles.Doctor);
        var record = await AddAsync(TestFixtures.CreatePatient());
        var boss = await SignInAsync("boss");
        await SaveAsync(boss, "Europe/London", null);

        var day = DateTime.UtcNow.Date.AddDays(7);
        var page = await boss.SubmitAsync("/appointments/create", "/appointments/create",
            ("PatientId", record.Id.ToString()), ("DoctorUserId", doctor.Id.ToString()),
            ("StartsAt", $"{day:yyyy-MM-dd}T09:00"), ("EndsAt", $"{day:yyyy-MM-dd}T09:30"), ("Type", "General"), ("Zone", "Africa/Harare"));

        Assert.Contains("time zone changed to Europe/London while this page was open", page);
        Assert.Contains("name=\"Zone\" value=\"Europe/London\"", page); // so that saving again works
        await using var context = CreateContext();
        Assert.Empty(await context.Appointments.ToListAsync());
    }

    [PostgresFact]
    public async Task OnlyAdmins_MayChangeIt_ToAKnownZone_WithoutOverwritingEachOther()
    {
        await AddStaffAsync("boss", UserRoles.Admin);
        var boss = await SignInAsync("boss");
        foreach (var (name, role) in new[] { ("clerk", UserRoles.Receptionist), ("dr.banda", UserRoles.Doctor), ("nurse", UserRoles.Nurse) })
        {
            await AddStaffAsync(name, role);
            Assert.Equal(HttpStatusCode.Forbidden, await (await SignInAsync(name)).StatusAsync("/settings"));
        }

        Assert.Contains("Choose a time zone from the list.", await SaveAsync(boss, "Atlantis/Capital", null));
        await SaveAsync(boss, "Europe/London", null);
        Assert.Contains("Someone else changed the time zone", await SaveAsync(boss, "Asia/Tokyo", null)); // from a page opened earlier
        await using var context = CreateContext();
        Assert.Equal("Europe/London", (await context.HospitalSettings.SingleAsync()).Value);
    }
}
