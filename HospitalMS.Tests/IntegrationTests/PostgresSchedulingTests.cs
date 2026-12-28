using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Common.Constants;
using HospitalMS.Common.Time;
using HospitalMS.Data.Extensions;
using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace HospitalMS.Tests.IntegrationTests;

/// <summary>Simultaneous bookings on a real database, and the staged constraint behind them.</summary>
public sealed class PostgresSchedulingTests : IAsyncLifetime
{
    private readonly PostgresDatabase _database = new();
    private readonly List<User> _doctors = [];
    private readonly List<Patient> _patients = [];
    private readonly List<User> _accounts = [];
    private static readonly DateTime Time = DateTime.UtcNow.Date.AddDays(3).AddHours(9);

    public async Task InitializeAsync()
    {
        await _database.InitializeAsync();
        if (PostgresDatabase.Server is null) return;
        await StartAsync();

        await using var context = _database.CreateContext();
        for (var i = 0; i < 4; i++) _doctors.Add(TestFixtures.CreateUser(role: UserRoles.Doctor));
        for (var i = 0; i < 8; i++)
        {
            _patients.Add(TestFixtures.CreatePatient());
            var account = TestFixtures.CreateUser(role: UserRoles.Patient);
            account.LinkedPatientId = _patients[i].Id;
            _accounts.Add(account);
        }
        context.Add(TestUser.Admin.ToAccount());
        context.AddRange(_doctors);
        context.AddRange(_patients);
        context.AddRange(_accounts);
        await context.SaveChangesAsync();
    }

    public Task DisposeAsync() => _database.DisposeAsync();

    private async Task StartAsync()
    {
        await using var services = new ServiceCollection().AddLogging()
            .AddScoped(_ => _database.CreateContext()).BuildServiceProvider();
        await services.InitializeHospitalDatabaseAsync();
    }

    private static AppointmentOverlapGuard Guard(HospitalDbContext context) =>
        new(context, NullLogger<AppointmentOverlapGuard>.Instance);

    /// <summary>Runs all at once, each with its own connection, and counts those that were not refused.</summary>
    private async Task<int> CountSuccessesAsync(int count, Func<HospitalDbContext, int, Task> action)
    {
        var results = await Task.WhenAll(Enumerable.Range(0, count).Select(async i =>
        {
            await using var context = _database.CreateContext();
            try { await action(context, i); return true; }
            catch (InvalidOperationException) { return false; }
            catch (DbUpdateConcurrencyException) { return false; }
        }));
        return results.Count(ok => ok);
    }

    private async Task<Appointment> AddAsync(int doctor, int patient, DateTime at, int minutes = 30)
    {
        var appointment = TestFixtures.CreateAppointment(patientId: _patients[patient].Id, doctorUserId: _doctors[doctor].Id);
        (appointment.ScheduledAtUtc, appointment.DurationMinutes) = (at, minutes);
        await using var context = _database.CreateContext();
        context.Add(appointment);
        await context.SaveChangesAsync();
        return appointment;
    }

    private async Task AssertNoOverlapsAsync(int expectedAppointments)
    {
        await using var context = _database.CreateContext();
        Assert.Empty((await Guard(context).GetReportAsync()).Overlaps);
        Assert.Equal(expectedAppointments, await context.Appointments.CountAsync());
    }

    [PostgresFact]
    public async Task SeveralStaff_BookingOneDoctorAtOnce_OneSucceeds()
    {
        // Different starts and lengths that all touch the same quarter of an hour.
        Assert.Equal(1, await CountSuccessesAsync(8, (context, i) => TestServices.Appointments(context)
            .CreateAsync(new(_patients[i].Id, _doctors[0].Id, Time.AddMinutes(-i), 30))));
        await AssertNoOverlapsAsync(1);
    }

    [PostgresFact]
    public async Task PatientsAndReceptionists_BookingOneDoctorAtOnce_OneSucceeds()
    {
        Assert.Equal(1, await CountSuccessesAsync(8, async (context, i) =>
        {
            if (i % 2 == 0) await TestServices.Portal(context).BookAppointmentAsync(_accounts[i].Id, new(_doctors[0].Id, Time));
            else await TestServices.Appointments(context).CreateAsync(new(_patients[i].Id, _doctors[0].Id, Time));
        }));
        await AssertNoOverlapsAsync(1);
    }

    [PostgresFact]
    public async Task OnePatient_BookedWithSeveralDoctorsAtOnce_GetsOneAppointment()
    {
        Assert.Equal(1, await CountSuccessesAsync(4, async (context, i) =>
        {
            if (i % 2 == 0) await TestServices.Portal(context).BookAppointmentAsync(_accounts[0].Id, new(_doctors[i].Id, Time));
            else await TestServices.Appointments(context).CreateAsync(new(_patients[0].Id, _doctors[i].Id, Time));
        }));
        await AssertNoOverlapsAsync(1);
    }

    [PostgresFact]
    public async Task CrossedBookings_DoNotBlockEachOther()
    {
        // Doctor and patient in every combination: without a fixed order of locks these would deadlock.
        var booked = await CountSuccessesAsync(16, (context, i) => TestServices.Appointments(context)
            .CreateAsync(new(_patients[i % 4].Id, _doctors[i / 4].Id, Time.AddHours((i % 4 + i / 4) % 4))));
        Assert.Equal(16, booked);
        await AssertNoOverlapsAsync(16);
    }

    [PostgresFact]
    public async Task SeveralAppointments_MovedToOneTimeAtOnce_OneSucceeds()
    {
        var booked = new List<Appointment>();
        for (var i = 0; i < 6; i++) booked.Add(await AddAsync(0, i, Time.AddHours(i + 1)));

        Assert.Equal(1, await CountSuccessesAsync(6, async (context, i) =>
        {
            if (i % 2 == 0) await TestServices.Portal(context).RescheduleAppointmentAsync(_accounts[i].Id, booked[i].Id, Time);
            else await TestServices.Appointments(context).UpdateAsync(booked[i].Id, new(Time, 30, "General", null, null));
        }));
        await AssertNoOverlapsAsync(6);
    }

    [PostgresFact]
    public async Task OneAppointment_ChangedFromTwoOldReads_KeepsTheFirstChange()
    {
        var booked = await AddAsync(0, 0, Time);
        await using var first = _database.CreateContext();
        await using var second = _database.CreateContext();
        await first.Appointments.SingleAsync(a => a.Id == booked.Id);

        await TestServices.Appointments(second).UpdateAsync(booked.Id, new(Time.AddHours(2), 30, "General", null, null));
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() =>
            TestServices.Appointments(first).UpdateAsync(booked.Id, new(Time.AddHours(4), 30, "General", null, null)));

        await using var check = _database.CreateContext();
        Assert.Equal(Time.AddHours(2), (await check.Appointments.SingleAsync()).ScheduledAtUtc);
    }

    // ── Status changes ──────────────────────────────────────────────────────

    private async Task<List<AppointmentStatusChange>> HistoryAsync(Guid id)
    {
        await using var context = _database.CreateContext();
        return await context.AppointmentStatusChanges.Where(c => c.AppointmentId == id).OrderBy(c => c.ChangedAtUtc).ToListAsync();
    }

    private async Task<Appointment> AddTodayAsync(int doctor, int patient, string status, int minutesFromNow = 0)
    {
        var appointment = await AddAsync(doctor, patient, DateTime.UtcNow.AddMinutes(minutesFromNow));
        await using var context = _database.CreateContext();
        await context.Appointments.Where(a => a.Id == appointment.Id).ExecuteUpdateAsync(s => s.SetProperty(a => a.Status, status));
        return appointment;
    }

    [PostgresFact]
    public async Task ConsultationStartedTwiceAtOnce_StartsOnce_WithOneEncounter()
    {
        var visit = await AddTodayAsync(0, 0, AppointmentStatus.WaitingForDoctor);
        Assert.Equal(1, await CountSuccessesAsync(6, (context, _) =>
            TestServices.Appointments(context).PatchStatusAsync(visit.Id, new(AppointmentStatus.InProgress))));

        await using var check = _database.CreateContext();
        Assert.Equal(1, await check.ClinicalEncounters.CountAsync(e => e.AppointmentId == visit.Id));
        Assert.Single(await HistoryAsync(visit.Id));
    }

    [PostgresFact]
    public async Task OrderingAndStartingAtOnce_ShareOneEncounter()
    {
        var visit = await AddTodayAsync(0, 0, AppointmentStatus.WaitingForDoctor);
        await CountSuccessesAsync(8, async (context, i) =>
        {
            if (i % 2 == 0) await TestServices.Encounters(context).OpenForAppointmentAsync(visit.Id);
            else await TestServices.Appointments(context).PatchStatusAsync(visit.Id, new(AppointmentStatus.InProgress));
        });

        await using var check = _database.CreateContext();
        Assert.Equal(1, await check.ClinicalEncounters.CountAsync(e => e.AppointmentId == visit.Id));
        Assert.Equal(AppointmentStatus.InProgress, (await check.Appointments.SingleAsync(a => a.Id == visit.Id)).Status);
    }

    [PostgresFact]
    public async Task CancelAndCheckInAtOnce_LeaveAHistoryThatFits()
    {
        var visit = await AddTodayAsync(0, 0, AppointmentStatus.Confirmed);
        await CountSuccessesAsync(2, async (context, i) =>
        {
            if (i == 0) await TestServices.Appointments(context).CancelAsync(visit.Id, new("Called"));
            else await TestServices.Appointments(context).PatchStatusAsync(visit.Id, new(AppointmentStatus.CheckedIn));
        });

        // Either only cancelled, or checked in and then cancelled; never checked in after the cancellation.
        var history = await HistoryAsync(visit.Id);
        Assert.Equal(AppointmentStatus.Cancelled, history[^1].ToStatus);
        for (var i = 1; i < history.Count; i++) Assert.Equal(history[i - 1].ToStatus, history[i].FromStatus);
    }

    [PostgresFact]
    public async Task EveryoneArrivingAtOnce_GetsTheirOwnNumber_AndWalkInsTheirOwnTime()
    {
        var booked = new List<Appointment>();
        for (var i = 0; i < 4; i++) booked.Add(await AddTodayAsync(1, i, AppointmentStatus.Scheduled, 30 * i));

        Assert.Equal(8, await CountSuccessesAsync(8, async (context, i) =>
        {
            if (i < 4) await TestServices.Appointments(context).PatchStatusAsync(booked[i].Id, new(AppointmentStatus.CheckedIn));
            else await TestServices.Appointments(context).RegisterWalkInAsync(new(_patients[i].Id, _doctors[1].Id));
        }));

        await using var check = _database.CreateContext();
        Assert.Equal(Enumerable.Range(1, 8), (await check.Appointments.Select(a => a.QueueNumber!.Value).ToListAsync()).Order());
        await AssertNoOverlapsAsync(8);
    }

    [PostgresFact]
    public async Task ListAndSearch_RunOnPostgres()
    {
        var visit = await AddAsync(0, 0, Time);
        await using var context = _database.CreateContext();
        var service = TestServices.Appointments(context);
        await service.RecordVitalsAsync(visit.Id, _doctors[0].Id, new(HeartRateBpm: 70));

        var page = await service.SearchAsync(new(DoctorUserId: _doctors[0].Id, FromUtc: Time, ToUtc: Time.AddMinutes(1), Text: "jane DOE"), 1, 10);
        Assert.Equal(70, Assert.Single(page.Items).PreConsultVitals!.HeartRateBpm);
        Assert.Equal(_doctors[0].Username, page.Items[0].DoctorName);
        Assert.Empty((await service.SearchAsync(new(Text: "nobody"), 1, 10)).Items);
        Assert.Single(await service.GetAllAsync(patientId: _patients[0].Id));
    }

    [PostgresFact]
    public async Task BoardsResultsAndTimeline_RunOnPostgres()
    {
        var sample = new VisitSample();
        await using (var context = _database.CreateContext()) await sample.SaveAsync(context);
        var clock = new HospitalClock(TimeZoneInfo.Utc, new FixedTime(VisitSample.Now.AddHours(1)));
        var doctor = new TestUser(sample.Doctor.Id, UserRoles.Doctor);

        await using var check = _database.CreateContext();
        var visits = new VisitQueueService(check, clock);
        var visit = Assert.Single((await visits.GetBoardAsync(null, sample.Doctor.Id, [AppointmentStatus.InProgress], "jane")).Visits);
        Assert.Equal((1, 2, sample.Encounter.Id), (visit.PendingResults, visit.ResultsToReview, visit.OpenEncounterId));
        Assert.Empty(await visits.GetUnbilledAsync(30));

        Assert.Equal(1, await CountSuccessesAsync(4, (context, _) =>
            new ResultReviewService(context, clock, doctor).ReviewAsync(ResultKind.Lab, sample.Resulted.Id)));
        var results = await new ResultReviewService(check, clock, doctor).GetWorklistAsync(new());
        Assert.Equal((3, 1, 1, 1), (results.Page.Total, results.Counts[ResultState.AwaitingProcessing],
            results.Counts[ResultState.AwaitingReview], results.Counts[ResultState.Reviewed]));

        var timeline = await new PatientTimelineService(check, doctor, HospitalIdentity.Default).GetAsync(sample.Patient.Id, new(Take: 100));
        Assert.Equal(TimelineEventType.All.Order(), timeline!.Events.Select(e => e.Type).Distinct().Order());
    }

    // ── The constraint in the database ──────────────────────────────────────

    [PostgresFact]
    public async Task Report_FindsOverlapsAndBadDurations_AndChangesNothing()
    {
        await AddAsync(0, 0, Time);
        await AddAsync(0, 1, Time.AddMinutes(15));
        await AddAsync(1, 0, Time.AddMinutes(29));
        await AddAsync(1, 2, Time.AddDays(-30));
        await AddAsync(1, 3, Time.AddDays(-30));
        await AddAsync(2, 4, Time, minutes: 0);
        await AddAsync(2, 5, Time.AddMinutes(60)); // touches nothing

        await using var context = _database.CreateContext();
        var report = await Guard(context).GetReportAsync();

        Assert.Equal((2, 1), (report.UpcomingOverlaps, report.PastOverlaps));
        Assert.Equal((1, 0), (report.UpcomingInvalidDurations, report.PastInvalidDurations));
        Assert.Equal(["Doctor", "Patient"], report.Overlaps.Where(o => o.IsUpcoming).Select(o => o.SharedBy).Order());
        Assert.False(report.Ready);
        Assert.False(report.ConstraintActive);
        Assert.Equal(7, await context.Appointments.CountAsync());
    }

    [PostgresFact]
    public async Task Enabling_IsRefusedQuietly_WhileUpcomingAppointmentsOverlap_AndTheApplicationStillStarts()
    {
        await AddAsync(0, 0, Time);
        await AddAsync(0, 1, Time);
        await using var context = _database.CreateContext();

        Assert.False(await Guard(context).TryEnableAsync());
        await StartAsync();

        Assert.Equal(2, await context.Appointments.CountAsync());
        // The application's own check goes on without it.
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            TestServices.Appointments(context).CreateAsync(new(_patients[2].Id, _doctors[0].Id, Time)));
    }

    [PostgresFact]
    public async Task Enabled_TheDatabaseItselfRefusesOverlaps_ButKeepsOldOnes()
    {
        await AddAsync(0, 0, Time.AddDays(-30));
        await AddAsync(0, 1, Time.AddDays(-30));
        await AddAsync(0, 0, Time);
        await using var context = _database.CreateContext();
        Assert.True((await Guard(context).GetReportAsync()).Ready);
        Assert.True(await Guard(context).TryEnableAsync());
        Assert.True(await Guard(context).TryEnableAsync()); // at the next start
        Assert.True((await Guard(context).GetReportAsync()).ConstraintActive);

        // Straight into the table, past the application's check.
        await Assert.ThrowsAsync<DbUpdateException>(() => AddAsync(0, 1, Time.AddMinutes(29)));
        await Assert.ThrowsAsync<DbUpdateException>(() => AddAsync(1, 0, Time.AddMinutes(-29)));
        await AddAsync(0, 1, Time.AddMinutes(30));
        await StartAsync();

        // Cancelling gives the time back.
        await context.Appointments.Where(a => a.ScheduledAtUtc == Time)
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.Status, AppointmentStatus.Cancelled));
        await TestServices.Appointments(context).CreateAsync(new(_patients[2].Id, _doctors[0].Id, Time));
    }
}
