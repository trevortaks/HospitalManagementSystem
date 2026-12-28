using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Common.Constants;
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
