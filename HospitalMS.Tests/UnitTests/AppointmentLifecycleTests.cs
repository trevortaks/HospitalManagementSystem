using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Common.Constants;
using HospitalMS.Common.Time;
using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace HospitalMS.Tests.UnitTests;

public sealed class AppointmentLifecycleTests : IntegrationTestBase
{
    private static readonly DateTime Now = new(2027, 1, 4, 9, 7, 0, DateTimeKind.Utc);
    private readonly HospitalClock _clock = new(TimeZoneInfo.Utc, new FixedTime(Now));
    private readonly User _doctor = TestFixtures.CreateUser(role: UserRoles.Doctor);
    private readonly Patient _patient = TestFixtures.CreatePatient();
    private readonly TestUser _nurse = new(Guid.NewGuid(), UserRoles.Nurse);
    private readonly TestUser _receptionist = new(Guid.NewGuid(), UserRoles.Receptionist);
    private TestUser DoctorUser => new(_doctor.Id, UserRoles.Doctor);

    protected override async Task SeedAsync(HospitalDbContext context)
    {
        context.AddRange(_doctor, _patient, _nurse.ToAccount(), _receptionist.ToAccount(), TestUser.Admin.ToAccount());
        await context.SaveChangesAsync();
    }

    private AppointmentService As(TestUser user) => TestServices.Appointments(CreateContext(), _clock, user);

    private Task<AppointmentResponse> SetAsync(TestUser user, Guid id, string status, string? reason = null) =>
        As(user).PatchStatusAsync(id, new(status, reason));

    private async Task<Guid> AddAsync(string status = AppointmentStatus.Scheduled, DateTime? at = null, Guid? patientId = null)
    {
        var appointment = TestFixtures.CreateAppointment(patientId: patientId ?? _patient.Id, doctorUserId: _doctor.Id, status: status);
        appointment.ScheduledAtUtc = at ?? Now;
        Context.Add(appointment);
        await Context.SaveChangesAsync();
        return appointment.Id;
    }

    private async Task<Guid> AddPatientAsync()
    {
        var patient = TestFixtures.CreatePatient(firstName: "Other");
        Context.Add(patient);
        await Context.SaveChangesAsync();
        return patient.Id;
    }

    [Fact]
    public async Task AVisit_GoesFromBookingToCompletion_WithItsHistory()
    {
        var id = (await As(_receptionist).CreateAsync(new(_patient.Id, _doctor.Id, Now.AddMinutes(20), Reason: "Cough"))).Id;
        await SetAsync(_receptionist, id, AppointmentStatus.Confirmed);
        var arrived = await SetAsync(_receptionist, id, AppointmentStatus.CheckedIn);
        Assert.Equal((Now, 1), (arrived.ArrivedAtUtc, arrived.QueueNumber));

        await SetAsync(_nurse, id, AppointmentStatus.InTriage);
        await As(_nurse).RecordVitalsAsync(id, _nurse.Id, new(HeartRateBpm: 72, Notes: "Calm"));
        Assert.Equal(AppointmentStatus.InTriage, (await As(_nurse).GetByIdAsync(id))!.Status);
        await SetAsync(_nurse, id, AppointmentStatus.WaitingForDoctor);

        await SetAsync(DoctorUser, id, AppointmentStatus.InProgress);
        var encounter = await CreateContext().ClinicalEncounters.SingleAsync(e => e.AppointmentId == id);
        Assert.Equal((false, "Cough", _doctor.Id), (encounter.IsClosed, encounter.ChiefComplaint, encounter.AttendingDoctorId));

        await SetAsync(DoctorUser, id, AppointmentStatus.Completed);
        Assert.True((await CreateContext().ClinicalEncounters.SingleAsync()).IsClosed);

        var history = await CreateContext().AppointmentStatusChanges.Where(c => c.AppointmentId == id).ToListAsync();
        Assert.Equal(
            [
                (null, "Scheduled", _receptionist.Id), ("Scheduled", "Confirmed", _receptionist.Id), ("Confirmed", "CheckedIn", _receptionist.Id),
                ("CheckedIn", "InTriage", _nurse.Id), ("InTriage", "WaitingForDoctor", _nurse.Id),
                ("WaitingForDoctor", "InProgress", _doctor.Id), ("InProgress", "Completed", _doctor.Id)
            ],
            history.Select(c => (c.FromStatus, c.ToStatus, c.ChangedByUserId)));
    }

    /// <summary>Every pair of statuses with every role: only what the table allows gets through.</summary>
    [Fact]
    public async Task OnlyListedTransitions_ByListedRoles_AreAccepted()
    {
        TestUser[] users = [TestUser.Admin, DoctorUser, _nurse, _receptionist, new(Guid.NewGuid(), UserRoles.Pharmacist)];
        foreach (var from in AppointmentStatus.All)
        foreach (var to in AppointmentStatus.All)
        foreach (var user in users)
        {
            await using (var context = CreateContext())
            {
                context.RemoveRange(await context.Appointments.ToListAsync());
                await context.SaveChangesAsync();
            }
            Context.ChangeTracker.Clear();
            var id = await AddAsync(from);
            var change = () => to == AppointmentStatus.Cancelled
                ? As(user).CancelAsync(id, new("Because"))
                : SetAsync(user, id, to, "Because");

            var rule = AppointmentLifecycle.Find(from, to);
            if (rule is null) await Assert.ThrowsAsync<InvalidOperationException>(change);
            else if (!rule.Roles.Contains(user.Role)) await Assert.ThrowsAsync<UnauthorizedAccessException>(change);
            else Assert.Equal(to, (await change()).Status);
        }
    }

    [Fact]
    public void TheRules_KeepTheseBoundaries()
    {
        Assert.DoesNotContain(AppointmentLifecycle.Rules, r => r.From is AppointmentStatus.Completed or AppointmentStatus.Cancelled);
        Assert.All(AppointmentLifecycle.Rules.Where(r => r.To == AppointmentStatus.Cancelled), r => Assert.True(r.NeedsReason));
        Assert.DoesNotContain(AppointmentLifecycle.Rules, r => r.Roles.Contains(UserRoles.Patient));
        // Only doctors (and Admins) begin and end consultations.
        Assert.All(AppointmentLifecycle.Rules.Where(r => r.To is AppointmentStatus.InProgress or AppointmentStatus.Completed),
            r => Assert.Equal([UserRoles.Admin, UserRoles.Doctor], r.Roles));
        Assert.Equal(AppointmentLifecycle.Rules.Count, AppointmentLifecycle.Rules.DistinctBy(r => (r.From, r.To)).Count());
    }

    [Fact]
    public async Task ExceptionsNeedAReason()
    {
        var id = await AddAsync(AppointmentStatus.CheckedIn);
        await Assert.ThrowsAsync<ArgumentException>(() => SetAsync(_nurse, id, AppointmentStatus.WaitingForDoctor));
        await Assert.ThrowsAsync<ArgumentException>(() => As(_receptionist).CancelAsync(id, new("  ")));
        await SetAsync(_nurse, id, AppointmentStatus.WaitingForDoctor, "Only a prescription");
        Assert.Equal("Only a prescription", (await CreateContext().AppointmentStatusChanges.SingleAsync()).Reason);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    public async Task StartingAConsultation_OpensAnEncounter_OnlyWithoutAnOpenOne(int existing, int opened)
    {
        var id = await AddAsync(AppointmentStatus.WaitingForDoctor);
        if (existing > 0)
        {
            Context.Add(TestFixtures.CreateEncounter(patientId: _patient.Id, attendingDoctorId: _doctor.Id, appointmentId: id));
            await Context.SaveChangesAsync();
        }
        await SetAsync(DoctorUser, id, AppointmentStatus.InProgress);
        Assert.Equal(existing + opened, await CreateContext().ClinicalEncounters.CountAsync());
    }

    [Fact]
    public async Task OtherChanges_OpenNoEncounter()
    {
        await SetAsync(_receptionist, await AddAsync(), AppointmentStatus.Confirmed);
        Assert.Empty(CreateContext().ClinicalEncounters);
    }

    [Theory]
    [InlineData(AppointmentStatus.Scheduled)]
    [InlineData(AppointmentStatus.Confirmed)]
    [InlineData(AppointmentStatus.CheckedIn)]
    public async Task RecordingVitals_DoesNotChangeTheStatus(string status)
    {
        var id = await AddAsync(status);
        await As(_nurse).RecordVitalsAsync(id, _nurse.Id, new(HeartRateBpm: 72));
        await As(_nurse).RecordVitalsAsync(id, _nurse.Id, new(WeightKg: 70));

        var saved = (await As(_nurse).GetByIdAsync(id))!;
        Assert.Equal((status, 72, 70m), (saved.Status, saved.PreConsultVitals!.HeartRateBpm, saved.PreConsultVitals.WeightKg));
        Assert.Empty(CreateContext().ClinicalEncounters);
    }

    [Fact]
    public async Task Vitals_RefuseImpossibleNumbers_AndFinishedVisits()
    {
        var id = await AddAsync(AppointmentStatus.InTriage);
        await Assert.ThrowsAsync<ArgumentException>(() => As(_nurse).RecordVitalsAsync(id, _nurse.Id, new(HeartRateBpm: -1)));
        await Assert.ThrowsAsync<ArgumentException>(() => As(_nurse).RecordVitalsAsync(id, _nurse.Id, new(OxygenSaturationPct: 101)));
        var done = await AddAsync(AppointmentStatus.Completed);
        await Assert.ThrowsAsync<InvalidOperationException>(() => As(_nurse).RecordVitalsAsync(done, _nurse.Id, new(HeartRateBpm: 70)));
    }

    [Fact]
    public async Task CheckIn_IsForToday_AndCanBeUndone()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await SetAsync(_receptionist, await AddAsync(at: Now.AddDays(1)), AppointmentStatus.CheckedIn));

        var id = await AddAsync();
        await SetAsync(_receptionist, id, AppointmentStatus.CheckedIn);
        var undone = await SetAsync(_receptionist, id, AppointmentStatus.Scheduled, "Wrong patient");
        Assert.Equal((null, null), (undone.ArrivedAtUtc, undone.QueueNumber));
    }

    [Fact]
    public async Task NothingHappensToAVisit_BeforeItsDay()
    {
        var id = await AddAsync(at: Now.AddHours(24));
        foreach (var status in new[] { AppointmentStatus.InProgress, AppointmentStatus.Completed, AppointmentStatus.NoShow })
            await Assert.ThrowsAsync<InvalidOperationException>(() => SetAsync(DoctorUser, id, status));
        Assert.Equal(AppointmentStatus.Confirmed, (await SetAsync(DoctorUser, id, AppointmentStatus.Confirmed)).Status);

        // A visit of an earlier day can still be recorded, and so can one just after midnight.
        Assert.Equal(AppointmentStatus.Completed, (await SetAsync(DoctorUser, await AddAsync(at: Now.AddDays(-3)), AppointmentStatus.Completed)).Status);
        var late = new HospitalClock(TimeZoneInfo.Utc, new FixedTime(Now.AddHours(14.5)));
        Assert.True(AppointmentLifecycle.FitsDay(AppointmentStatus.InProgress, Now.AddHours(15), late));
    }

    [Fact]
    public async Task PuttingTriageOff_KeepsTheArrivalAndTheNumber()
    {
        var id = await AddAsync();
        await SetAsync(_receptionist, id, AppointmentStatus.CheckedIn);
        await SetAsync(_receptionist, await AddAsync(at: Now.AddHours(1), patientId: await AddPatientAsync()), AppointmentStatus.CheckedIn);
        await SetAsync(_nurse, id, AppointmentStatus.InTriage);
        Assert.Equal(1, (await SetAsync(_nurse, id, AppointmentStatus.CheckedIn, "Emergency next door")).QueueNumber);
    }

    [Fact]
    public async Task NoShow_CanComeAfterAll_UnlessTheTimeWasTakenOrIsLongAgo()
    {
        var id = await AddAsync(at: Now.AddMinutes(-40));
        await SetAsync(_receptionist, id, AppointmentStatus.NoShow);
        Assert.Equal(AppointmentStatus.Scheduled, (await SetAsync(_receptionist, id, AppointmentStatus.Scheduled, "Bus was late")).Status);

        await SetAsync(_receptionist, id, AppointmentStatus.NoShow);
        await AddAsync(at: Now.AddMinutes(-30), patientId: await AddPatientAsync());
        await Assert.ThrowsAsync<InvalidOperationException>(() => SetAsync(_receptionist, id, AppointmentStatus.Scheduled, "Bus was late"));
        Assert.Equal(AppointmentStatus.NoShow, (await As(_receptionist).GetByIdAsync(id))!.Status);

        var old = await AddAsync(AppointmentStatus.NoShow, Now.AddDays(-3));
        await Assert.ThrowsAsync<InvalidOperationException>(() => SetAsync(_receptionist, old, AppointmentStatus.Scheduled, "Came"));
    }

    [Fact]
    public async Task ClosingTheEncounter_CompletesTheVisit_AndIsRecorded()
    {
        var id = await AddAsync(AppointmentStatus.WaitingForDoctor);
        var encounters = TestServices.Encounters(CreateContext(), _clock, DoctorUser);
        var encounter = await encounters.OpenForAppointmentAsync(id);
        Assert.Equal(AppointmentStatus.InProgress, (await As(_nurse).GetByIdAsync(id))!.Status);
        await encounters.CloseAsync(encounter.Id);
        Assert.Equal(AppointmentStatus.Completed, (await As(_nurse).GetByIdAsync(id))!.Status);
        Assert.Equal(["InProgress", "Completed"], (await As(_nurse).GetHistoryAsync(id))!.Select(h => h.ToStatus));
    }

    [Fact]
    public async Task ASecondOpenEncounter_ForTheSameVisit_IsRefused()
    {
        var id = await AddAsync(AppointmentStatus.InProgress);
        var encounters = TestServices.Encounters(CreateContext(), _clock, DoctorUser);
        await encounters.CreateAsync(new(_patient.Id, _doctor.Id, EncounterType.Outpatient, id));
        await Assert.ThrowsAsync<InvalidOperationException>(() => encounters.CreateAsync(new(_patient.Id, _doctor.Id, EncounterType.Outpatient, id)));
        await Assert.ThrowsAsync<ArgumentException>(async () =>
            await encounters.CreateAsync(new(await AddPatientAsync(), _doctor.Id, EncounterType.Outpatient, id)));
    }

    // ── Walk-ins ────────────────────────────────────────────────────────────

    [Fact]
    public async Task WalkIn_IsCheckedInAtTheNextFreeTime()
    {
        var walkIn = await As(_receptionist).RegisterWalkInAsync(new(_patient.Id, _doctor.Id, Reason: "Fever"));
        Assert.Equal((AppointmentStatus.CheckedIn, true, Now, Now, 1),
            (walkIn.Status, walkIn.IsWalkIn, walkIn.ScheduledAtUtc, walkIn.ArrivedAtUtc, walkIn.QueueNumber));

        await AddAsync(at: Now.AddMinutes(40), patientId: await AddPatientAsync()); // 9:47 to 10:17; 9:37 is too short
        var next = await As(_receptionist).RegisterWalkInAsync(new(await AddPatientAsync(), _doctor.Id));
        Assert.Equal((Now.AddMinutes(70), 2), (next.ScheduledAtUtc, next.QueueNumber));
    }

    [Fact]
    public async Task WalkIn_IsNeverTurnedAwayByAFullCalendar_ButByLeave()
    {
        await TestServices.Schedules(CreateContext(), clock: _clock).SaveAsync(_doctor.Id, null,
            new(new(2027, 1, 1), null, 30, true, [new(DayOfWeek.Monday, new(9, 0), new(10, 0))]));
        await AddAsync(at: Now.AddMinutes(-7), patientId: await AddPatientAsync()); // 9:00 to 9:30
        Assert.Equal(new DateTime(2027, 1, 4, 9, 30, 0), (await As(_receptionist).RegisterWalkInAsync(new(_patient.Id, _doctor.Id))).ScheduledAtUtc);
        Assert.Equal(new DateTime(2027, 1, 4, 10, 0, 0),
            (await As(_receptionist).RegisterWalkInAsync(new(await AddPatientAsync(), _doctor.Id))).ScheduledAtUtc);

        await TestServices.Schedules(CreateContext(), clock: _clock)
            .AddDateChangeAsync(_doctor.Id, new(new(2027, 1, 4), null, DateChangeKind.Unavailable));
        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await As(_receptionist).RegisterWalkInAsync(new(await AddPatientAsync(), _doctor.Id)));
    }

    [Fact]
    public async Task WalkIn_WithABookingToday_UsesTheBooking()
    {
        await AddAsync(at: Now.AddHours(3));
        var refused = await Assert.ThrowsAsync<InvalidOperationException>(() => As(_receptionist).RegisterWalkInAsync(new(_patient.Id, _doctor.Id)));
        Assert.Contains("12:07", refused.Message);
    }

    // ── Deleting ────────────────────────────────────────────────────────────

    [Fact]
    public async Task Delete_IsForMistakes_NotForVisits()
    {
        await As(TestUser.Admin).DeleteAsync(await AddAsync());
        var visited = await AddAsync();
        await SetAsync(_receptionist, visited, AppointmentStatus.CheckedIn);
        await Assert.ThrowsAsync<InvalidOperationException>(() => As(TestUser.Admin).DeleteAsync(visited));
        var completed = await AddAsync(AppointmentStatus.Completed);
        await Assert.ThrowsAsync<InvalidOperationException>(() => As(TestUser.Admin).DeleteAsync(completed));
    }
}
