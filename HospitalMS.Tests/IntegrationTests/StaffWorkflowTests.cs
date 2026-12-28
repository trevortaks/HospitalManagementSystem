using System.Net;
using HospitalMS.Business.Models;
using HospitalMS.Common.Constants;
using HospitalMS.Common.Time;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace HospitalMS.Tests.IntegrationTests;

/// <summary>Follows outpatient visits through the pages of reception, nurses, doctors and the lab, in a hospital that is not on UTC.</summary>
public sealed class StaffWorkflowTests() : WebWorkflow("Africa/Harare")
{
    private static readonly HospitalClock Clock = new(TimeZoneInfo.FindSystemTimeZoneById("Africa/Harare"));

    [PostgresFact]
    public async Task WalkIn_GoesFromReceptionThroughTriageAndConsultation_ToReviewedResultsAndTheTimeline()
    {
        var record = await AddAsync(TestFixtures.CreatePatient(firstName: "Jane", medicalRecordNumber: "MRN-1"));
        var panel = await AddAsync(TestFixtures.CreateLabOrderPanel(name: "Full blood count"));
        var doctor = await AddStaffAsync("dr.banda", UserRoles.Doctor);
        foreach (var (name, role) in new[] { ("clerk", UserRoles.Receptionist), ("nurse", UserRoles.Nurse), ("lab", UserRoles.LabTechnician), ("boss", UserRoles.Admin) })
            await AddStaffAsync(name, role);
        await AddStaffAsync("jane", UserRoles.Patient, record.Id);

        // Reception registers the walk-in, who gets the first number of the day.
        var clerk = await SignInAsync("clerk");
        var page = await clerk.SubmitAsync("/reception", "/reception/walk-in",
            ("PatientId", record.Id.ToString()), ("DoctorUserId", doctor.Id.ToString()), ("Type", "General"), ("Reason", "Headache"));
        Assert.Contains("Queue number 1.", page);
        var visit = await VisitAsync();
        Assert.Equal((AppointmentStatus.CheckedIn, true, 1), (visit.Status, visit.IsWalkIn, visit.QueueNumber!.Value));
        var status = $"/appointments/{visit.Id}/status";

        // The same patient at the desk again does not become a second visit.
        page = await clerk.SubmitAsync("/reception", "/reception/walk-in", ("PatientId", record.Id.ToString()), ("DoctorUserId", doctor.Id.ToString()));
        Assert.DoesNotContain("Queue number 2", page);
        Assert.Equal(visit.Id, (await VisitAsync()).Id);

        // The nurse takes the vitals. That alone does not move the patient on.
        var nurse = await SignInAsync("nurse");
        Assert.Contains("Headache", await nurse.OpenAsync("/dashboard")); // a nurse's dashboard is the triage queue
        await nurse.SubmitAsync("/triage", status, ("status", AppointmentStatus.InTriage), ("returnUrl", "/triage"));
        page = await nurse.SubmitAsync("/triage", $"/appointments/{visit.Id}/vitals",
            ("TemperatureCelsius", "37.2"), ("BloodPressureSystolic", "120"), ("BloodPressureDiastolic", "80"), ("Notes", "Looks tired"), ("returnUrl", "/triage"));
        Assert.Contains("Vitals recorded.", page);
        Assert.Contains("Looks tired", page);
        Assert.Equal(AppointmentStatus.InTriage, (await VisitAsync()).Status);
        await nurse.SubmitAsync("/triage", status, ("status", AppointmentStatus.WaitingForDoctor), ("returnUrl", "/triage"));

        // The doctor finds the patient waiting and starts, which opens the one encounter of the visit.
        var doctorsPages = await SignInAsync("dr.banda");
        Assert.Contains("Looks tired", await doctorsPages.OpenAsync("/doctor-queue"));
        page = await doctorsPages.SubmitAsync("/doctor-queue", status, ("status", AppointmentStatus.InProgress));
        Assert.Contains("Consultation Notes", page);
        var orders = $"/appointments/{visit.Id}/orders";
        page = await doctorsPages.SubmitAsync("/doctor-queue", status, ("status", AppointmentStatus.InProgress), ("returnUrl", orders));
        Assert.Contains("Consultation Notes", page); // a second click says so and changes nothing
        Assert.Contains("Full blood count", await doctorsPages.SubmitAsync(orders, $"{orders}/lab", ("panelIds", panel.Id.ToString()), ("priority", "Routine")));
        ClinicalEncounter encounter;
        LabOrder order;
        await using (var context = CreateContext())
        {
            encounter = await context.ClinicalEncounters.SingleAsync();
            order = await context.LabOrders.SingleAsync();
        }
        Assert.Equal(((Guid?)visit.Id, encounter.Id), (encounter.AppointmentId, order.EncounterId));

        // Completing the visit closes the encounter; the result comes in later and still needs the doctor.
        page = await doctorsPages.SubmitAsync(orders, status, ("status", AppointmentStatus.Completed), ("returnUrl", "/doctor-queue"));
        Assert.Contains("completed", page);
        var lab = await SignInAsync("lab");
        Assert.Contains("Full blood count", await lab.OpenAsync("/results"));
        Assert.Equal(HttpStatusCode.Forbidden, await lab.StatusAsync($"/patients/{record.Id}/timeline"));
        await lab.SubmitAsync($"/lab/orders/{order.Id}", $"/lab/orders/{order.Id}/results", ("RecordedByUserId", doctor.Id.ToString()), ("AnalyteName", "Haemoglobin"), ("Value", "9.1"), ("Unit", "g/dL"), ("Flag", LabResultFlag.Low));

        Assert.Contains("Results to review (1)", await doctorsPages.OpenAsync("/doctor-queue"));
        var review = $"/results/Lab/{order.Id}/review";
        Assert.Equal(HttpStatusCode.Forbidden, await nurse.SubmitStatusAsync("/triage", review)); // sees results but may not sign them off
        page = await doctorsPages.SubmitAsync("/results", review, ("returnUrl", "/results?State=Reviewed"));
        Assert.Contains("Marked as reviewed.", page);
        await using (var context = CreateContext())
        {
            order = await context.LabOrders.SingleAsync();
            Assert.Equal(doctor.Id, order.ReviewedByUserId);
            Assert.Equal("lab", await context.LabResults.Select(r => r.RecordedByUser.Username).SingleAsync()); // not whom the form names
            Assert.True((await context.ClinicalEncounters.SingleAsync()).IsClosed);
            Assert.Equal(["clerk", "nurse", "nurse", "dr.banda", "dr.banda"],
                await context.AppointmentStatusChanges.OrderBy(c => c.ChangedAtUtc).Select(c => c.ChangedByUser.Username).ToListAsync());
        }

        // Everyone reads as much of it as they may.
        var timeline = $"/patients/{record.Id}/timeline";
        page = await doctorsPages.OpenAsync(timeline);
        foreach (var text in new[] { "Walk-in visit", "Checked in", "Nursing observations", "Haemoglobin 9.1 g/dL (L)" }) Assert.Contains(text, page);
        Assert.DoesNotContain("Haemoglobin", await clerk.OpenAsync(timeline));
        var patient = await SignInAsync("jane");
        page = await patient.OpenAsync("/portal/visits");
        Assert.Contains("Walk-in visit", page);
        foreach (var hidden in new[] { "Looks tired", "Haemoglobin" }) Assert.DoesNotContain(hidden, page);

        // The invoice is still to be written, by a person.
        var boss = await SignInAsync("boss");
        Assert.Contains("MRN-1", await boss.OpenAsync("/billing/unbilled"));
        await using (var context = CreateContext()) Assert.False(await context.Invoices.AnyAsync());
    }

    [PostgresFact]
    public async Task Booking_IsInHospitalTime_ReportsConflicts_AndKeepsTheChangeOfSomeoneElse()
    {
        var jane = await AddAsync(TestFixtures.CreatePatient(firstName: "Jane"));
        var john = await AddAsync(TestFixtures.CreatePatient(firstName: "John"));
        var doctor = await AddStaffAsync("dr.banda", UserRoles.Doctor);
        await AddStaffAsync("clerk", UserRoles.Receptionist);
        var clerk = await SignInAsync("clerk");
        var day = Clock.Today.AddDays(3);

        (string, string)[] Form(Guid patient, string start, string end) =>
        [
            ("PatientId", patient.ToString()), ("DoctorUserId", doctor.Id.ToString()), ("StartsAt", $"{day:yyyy-MM-dd}T{start}"), ("EndsAt", $"{day:yyyy-MM-dd}T{end}"),
            ("Type", "General"), ("Reason", "Check")
        ];
        Assert.Contains("Appointment scheduled.", await clerk.SubmitAsync("/appointments/create", "/appointments/create", Form(jane.Id, "09:00", "09:30")));
        var booked = await VisitAsync();
        Assert.Equal((day.ToDateTime(new TimeOnly(7, 0)), 30), (booked.ScheduledAtUtc, booked.DurationMinutes)); // Harare is two hours ahead

        // Taken in the meantime: the form stays filled in. The free times leave it out.
        var page = await clerk.SubmitAsync("/appointments/create", "/appointments/create", Form(john.Id, "09:15", "09:45"));
        Assert.Contains("The doctor", page);
        Assert.Contains($"{day:yyyy-MM-dd}T09:15", page);
        page = await clerk.OpenAsync($"/appointments/free-times?doctorId={doctor.Id}&date={day:yyyy-MM-dd}&duration=30");
        Assert.DoesNotContain("\"09:00\"", page);
        Assert.Contains("\"09:30\"", page);

        // The list and the calendar find it on that day in the hospital.
        Assert.Contains("Jane", await clerk.OpenAsync($"/appointments?From={day:yyyy-MM-dd}&To={day:yyyy-MM-dd}&Text=jane"));
        Assert.Contains("No appointments match", await clerk.OpenAsync($"/appointments?From={day.AddDays(1):yyyy-MM-dd}"));
        foreach (var view in new[] { "day", "week", "month" })
            Assert.Contains("09:00–09:30", await clerk.OpenAsync($"/appointments/calendar?view={view}&date={day:yyyy-MM-dd}&doctorUserId={doctor.Id}"));

        // Two people edit it; the later one is told instead of overwriting.
        var edit = $"/appointments/{booked.Id}/edit";
        (string, string)[] Move(string start, string end) => [.. Form(jane.Id, start, end), ("Version", booked.Version.ToString())];
        Assert.Contains("Appointment updated.", await clerk.SubmitAsync(edit, edit, Move("11:00", "11:30")));
        page = await clerk.SubmitAsync(edit, edit, Move("14:00", "14:30"));
        Assert.DoesNotContain("Appointment updated.", page);
        Assert.Equal(day.ToDateTime(new TimeOnly(9, 0)), (await VisitAsync()).ScheduledAtUtc);

        // Cancelling needs a reason, and the reason stays on record.
        var status = $"/appointments/{booked.Id}/status";
        await clerk.SubmitAsync("/reception", status, ("status", AppointmentStatus.Cancelled));
        Assert.Equal(AppointmentStatus.Scheduled, (await VisitAsync()).Status);
        await clerk.SubmitAsync("/reception", status, ("status", AppointmentStatus.Cancelled), ("reason", "Patient is travelling"));
        Assert.Contains("Patient is travelling", await clerk.OpenAsync($"/appointments/{booked.Id}"));
        Assert.Equal(AppointmentStatus.Cancelled, (await VisitAsync()).Status);
    }

    [PostgresFact]
    public async Task Schedules_ShowAppointmentsThatNoLongerFit_AndLimitWhatThePortalOffers()
    {
        var record = await AddAsync(TestFixtures.CreatePatient(firstName: "Jane"));
        var doctor = await AddStaffAsync("dr.banda", UserRoles.Doctor);
        await AddStaffAsync("dr.moyo", UserRoles.Doctor);
        await AddStaffAsync("clerk", UserRoles.Receptionist);
        await AddStaffAsync("jane", UserRoles.Patient, record.Id);
        var day = Clock.Today.AddDays(7);
        var appointment = TestFixtures.CreateAppointment(patientId: record.Id, doctorUserId: doctor.Id);
        appointment.ScheduledAtUtc = Clock.ToUtc(day.ToDateTime(new TimeOnly(9, 0)));
        await AddAsync(appointment);

        var pages = await SignInAsync("dr.banda");
        var schedule = $"/schedules/{doctor.Id}";
        List<(string, string)> hours = [("Form.EffectiveFrom", $"{Clock.Today:yyyy-MM-dd}"), ("Form.SlotMinutes", "20"), ("Form.IsActive", "true")];
        foreach (var weekday in Enum.GetValues<DayOfWeek>())
        {
            void Line(string id, string kind, string start, string end) => hours.AddRange(
                [("Form.Periods.Index", id), ($"Form.Periods[{id}].DayOfWeek", weekday.ToString()), ($"Form.Periods[{id}].Kind", kind),
                 ($"Form.Periods[{id}].Start", start), ($"Form.Periods[{id}].End", end)]);
            Line($"w{(int)weekday}", SchedulePeriodKind.Work, "08:00", "12:00");
            Line($"b{(int)weekday}", SchedulePeriodKind.Break, "10:00", "10:30");
        }
        var page = await pages.SubmitAsync($"{schedule}/edit", $"{schedule}/edit", [.. hours]);
        Assert.Contains("Working hours saved.", page);
        Assert.Contains("Break 10:00–10:30", page);

        // Another doctor may look but not change it.
        var colleague = await SignInAsync("dr.moyo");
        Assert.DoesNotContain("Add dates", await colleague.OpenAsync(schedule));
        await colleague.SubmitAsync("/doctor-queue", $"{schedule}/date-changes", ("StartDate", $"{day:yyyy-MM-dd}"), ("Kind", DateChangeKind.Unavailable));
        await using (var context = CreateContext()) Assert.False(await context.DoctorDateChanges.AnyAsync());

        // Time off leaves the booking alone and lists it for reception.
        page = await pages.SubmitAsync(schedule, $"{schedule}/date-changes", ("StartDate", $"{day:yyyy-MM-dd}"), ("Kind", DateChangeKind.Unavailable), ("Note", "Private staff note"));
        Assert.Contains("1 upcoming appointment does not fit", page);
        Assert.Equal(AppointmentStatus.Scheduled, (await VisitAsync()).Status);
        var clerk = await SignInAsync("clerk");
        Assert.Contains($"/appointments/{appointment.Id}/edit", await clerk.OpenAsync("/schedules/affected"));

        // The patient sees free times, and neither why nor for whom others are taken.
        var patient = await SignInAsync("jane");
        page = await patient.OpenAsync($"/portal/doctors/{doctor.Id}/times?date={day:yyyy-MM-dd}");
        Assert.Contains("not available on this day", page);
        Assert.DoesNotContain("Private", page);
        page = await patient.OpenAsync($"/portal/doctors/{doctor.Id}/times?date={day.AddDays(1):yyyy-MM-dd}&duration=20");
        Assert.Contains("\"08:20\"", page);
        Assert.DoesNotContain("\"10:00\"", page);
        Assert.DoesNotContain(record.Id.ToString(), page);
    }

    [PostgresFact]
    public async Task Pages_OpenOnlyForTheirRoles()
    {
        var record = await AddAsync(TestFixtures.CreatePatient());
        var pages = new Dictionary<string, string[]>
        {
            ["/reception"] = [UserRoles.Admin, UserRoles.Receptionist],
            ["/triage"] = [UserRoles.Admin, UserRoles.Nurse],
            ["/doctor-queue"] = [UserRoles.Admin, UserRoles.Doctor],
            ["/results"] = [UserRoles.Admin, UserRoles.Doctor, UserRoles.Nurse, UserRoles.LabTechnician, UserRoles.Radiologist],
            ["/schedules"] = [UserRoles.Admin, UserRoles.Doctor, UserRoles.Nurse, UserRoles.Receptionist],
            ["/schedules/affected"] = [UserRoles.Admin, UserRoles.Doctor, UserRoles.Receptionist],
            ["/appointments"] = [UserRoles.Admin, UserRoles.Doctor, UserRoles.Nurse, UserRoles.Receptionist],
            ["/appointments/calendar"] = [UserRoles.Admin, UserRoles.Doctor, UserRoles.Nurse, UserRoles.Receptionist],
            ["/appointments/overlaps"] = [UserRoles.Admin],
            ["/billing/unbilled"] = [UserRoles.Admin, UserRoles.AccountsManager],
            [$"/patients/{record.Id}/timeline"] = [UserRoles.Admin, UserRoles.Doctor, UserRoles.Nurse, UserRoles.Receptionist],
        };
        foreach (var role in new[] { UserRoles.Admin, UserRoles.Doctor, UserRoles.Nurse, UserRoles.Receptionist, UserRoles.LabTechnician, UserRoles.Radiologist, UserRoles.AccountsManager, UserRoles.Patient })
        {
            await AddStaffAsync($"user-{role}", role, role == UserRoles.Patient ? record.Id : null);
            var browser = await SignInAsync($"user-{role}");
            foreach (var (url, roles) in pages)
                Assert.Equal((role, url, roles.Contains(role) ? HttpStatusCode.OK : HttpStatusCode.Forbidden), (role, url, await browser.StatusAsync(url)));
        }
    }

    private async Task<Appointment> VisitAsync()
    {
        await using var context = CreateContext();
        return await context.Appointments.AsNoTracking().SingleAsync();
    }
}
