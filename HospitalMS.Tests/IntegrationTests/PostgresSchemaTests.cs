using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Common.Constants;
using HospitalMS.Data.Extensions;
using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace HospitalMS.Tests.IntegrationTests;

/// <summary>What only a real database can show: the schema script, unique indexes and simultaneous requests.</summary>
public sealed class PostgresSchemaTests : IAsyncLifetime
{
    private const string LinkIndex = "UX_Users_LinkedPatientId";
    private readonly PostgresDatabase _database = new();

    public async Task InitializeAsync()
    {
        await _database.InitializeAsync();
        if (PostgresDatabase.Server is not null) await StartAsync();
    }

    public Task DisposeAsync() => _database.DisposeAsync();

    /// <summary>What the API does with the database every time it starts.</summary>
    private async Task StartAsync()
    {
        await using var services = new ServiceCollection().AddLogging()
            .AddScoped(_ => _database.CreateContext()).BuildServiceProvider();
        await services.InitializeHospitalDatabaseAsync();
    }

    private async Task<T> AddAsync<T>(T entity) where T : class
    {
        await using var context = _database.CreateContext();
        context.Add(entity);
        await context.SaveChangesAsync();
        return entity;
    }

    private async Task<User> AddLinkedPatientAsync()
    {
        var record = await AddAsync(TestFixtures.CreatePatient());
        var account = TestFixtures.CreateUser(role: UserRoles.Patient);
        account.LinkedPatientId = record.Id;
        return await AddAsync(account);
    }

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

    [PostgresFact]
    public async Task Schema_MatchesTheModel_AndCanRunAgainOverData()
    {
        var account = await AddLinkedPatientAsync();
        await StartAsync();

        await using var context = _database.CreateContext();
        Assert.NotNull((await context.Users.SingleAsync(u => u.Id == account.Id)).LinkedPatientId);
        Assert.Empty(await context.PatientLinkRequests.Include(r => r.User).Include(r => r.Patient).ToListAsync());
    }

    [PostgresFact]
    public async Task Start_Succeeds_WhenAnOldDatabaseHasTwoAccountsForOnePatient()
    {
        await using var context = _database.CreateContext();
        await context.Database.ExecuteSqlRawAsync($"DROP INDEX \"{LinkIndex}\"");
        var first = await AddLinkedPatientAsync();
        var second = TestFixtures.CreateUser(role: UserRoles.Patient);
        second.LinkedPatientId = first.LinkedPatientId;
        await AddAsync(second);

        await StartAsync();

        Assert.Equal(2, await context.Users.CountAsync(u => u.LinkedPatientId == first.LinkedPatientId));
    }

    [PostgresFact]
    public async Task OnePatient_CannotHaveTwoAccounts()
    {
        var first = await AddLinkedPatientAsync();
        var second = TestFixtures.CreateUser(role: UserRoles.Patient);
        second.LinkedPatientId = first.LinkedPatientId;
        await Assert.ThrowsAsync<DbUpdateException>(() => AddAsync(second));
    }

    [PostgresFact]
    public async Task SimultaneousBookings_ForOneTime_GiveItToOnePatient()
    {
        var doctor = await AddAsync(TestFixtures.CreateUser(role: UserRoles.Doctor));
        var patients = new List<User>();
        for (var i = 0; i < 8; i++) patients.Add(await AddLinkedPatientAsync());
        var time = DateTime.UtcNow.Date.AddDays(3).AddHours(9);

        var booked = await CountSuccessesAsync(8, (context, i) =>
            TestFixtures.PortalService(context).BookAppointmentAsync(patients[i].Id, new(doctor.Id, time)));

        Assert.Equal(1, booked);
        await using var check = _database.CreateContext();
        Assert.Equal(1, await check.Appointments.CountAsync());
    }

    [PostgresFact]
    public async Task SimultaneousBookings_ByStaffAndPatients_GiveTheTimeToOne()
    {
        var doctor = await AddAsync(TestFixtures.CreateUser(role: UserRoles.Doctor));
        var patients = new List<User>();
        for (var i = 0; i < 8; i++) patients.Add(await AddLinkedPatientAsync());
        var time = DateTime.UtcNow.Date.AddDays(3).AddHours(9);

        // Every booking overlaps every other one, but none starts at the same time.
        var booked = await CountSuccessesAsync(8, (context, i) => i % 2 == 0
            ? TestFixtures.PortalService(context).BookAppointmentAsync(patients[i].Id, new(doctor.Id, time.AddMinutes(i)))
            : TestFixtures.AppointmentService(context).CreateAsync(new(patients[i].LinkedPatientId!.Value, doctor.Id, time.AddMinutes(i))));

        Assert.Equal(1, booked);
    }

    [PostgresFact]
    public async Task Database_RefusesOverlaps_ThatNoServiceChecked()
    {
        var doctor = await AddAsync(TestFixtures.CreateUser(role: UserRoles.Doctor));
        var other = await AddAsync(TestFixtures.CreateUser(role: UserRoles.Doctor));
        var patient = await AddAsync(TestFixtures.CreatePatient());
        var second = await AddAsync(TestFixtures.CreatePatient());
        var time = DateTime.UtcNow.Date.AddDays(3);
        Task AddAppointmentAsync(User d, Patient p, int minutes, string status = AppointmentStatus.Scheduled)
        {
            var appointment = TestFixtures.CreateAppointment(patientId: p.Id, doctorUserId: d.Id, status: status);
            appointment.ScheduledAtUtc = time.AddMinutes(minutes);
            return AddAsync(appointment);
        }

        await AddAppointmentAsync(doctor, patient, 0);
        await AddAppointmentAsync(doctor, patient, 30); // starts as the first ends
        await AddAppointmentAsync(doctor, patient, 15, AppointmentStatus.Cancelled);
        foreach (var overlap in new[] { () => AddAppointmentAsync(doctor, second, 15), () => AddAppointmentAsync(other, patient, 15) })
        {
            var error = await Assert.ThrowsAsync<DbUpdateException>(overlap);
            Assert.Contains("EX_Appointments_", error.InnerException!.Message);
        }
    }

    [PostgresFact]
    public async Task Start_Succeeds_WhenAnOldDatabaseHasOverlappingAppointments()
    {
        const string constraints = "SELECT count(*)::int AS \"Value\" FROM pg_constraint WHERE conname LIKE 'EX_Appointments_%'";
        await using var context = _database.CreateContext();
        Assert.Equal(2, await context.Database.SqlQueryRaw<int>(constraints).SingleAsync());
        await context.Database.ExecuteSqlRawAsync(
            "ALTER TABLE \"Appointments\" DROP CONSTRAINT \"EX_Appointments_DoctorTime\", DROP CONSTRAINT \"EX_Appointments_PatientTime\"");
        var doctor = await AddAsync(TestFixtures.CreateUser(role: UserRoles.Doctor));
        var patient = await AddAsync(TestFixtures.CreatePatient());
        var first = await AddAsync(TestFixtures.CreateAppointment(patientId: patient.Id, doctorUserId: doctor.Id));
        await AddAsync(TestFixtures.CreateAppointment(patientId: patient.Id, doctorUserId: doctor.Id));
        var broken = TestFixtures.CreateAppointment(patientId: patient.Id, doctorUserId: doctor.Id);
        broken.DurationMinutes = -10; // the old code checked nothing
        await AddAsync(broken);

        await StartAsync();
        Assert.Equal(0, await context.Database.SqlQueryRaw<int>(constraints).SingleAsync());

        // Once staff have sorted it out, the next start adds the rules.
        await context.Appointments.Where(a => a.Id == first.Id).ExecuteUpdateAsync(a => a.SetProperty(x => x.Status, AppointmentStatus.Cancelled));
        await StartAsync();
        Assert.Equal(2, await context.Database.SqlQueryRaw<int>(constraints).SingleAsync());
    }

    [PostgresFact]
    public async Task TwoPeople_ChangingOneAppointment_DoNotOverwriteEachOther()
    {
        var doctor = await AddAsync(TestFixtures.CreateUser(role: UserRoles.Doctor));
        var patient = await AddAsync(TestFixtures.CreatePatient());
        var appointment = TestFixtures.CreateAppointment(patientId: patient.Id, doctorUserId: doctor.Id);
        appointment.ScheduledAtUtc = DateTime.UtcNow;
        await AddAsync(appointment);

        await using var first = _database.CreateContext();
        await first.Appointments.SingleAsync(); // loaded before the other change
        await using var second = _database.CreateContext();
        await TestFixtures.AppointmentService(second).CancelAsync(appointment.Id, new("Patient called"));

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() =>
            TestFixtures.AppointmentService(first).PatchStatusAsync(appointment.Id, new(AppointmentStatus.CheckedIn)));
    }

    [PostgresFact]
    public async Task Schedule_IsKeptAndRead()
    {
        var doctor = await AddAsync(TestFixtures.CreateUser(role: UserRoles.Doctor));
        var day = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(3);
        await using var context = _database.CreateContext();
        var service = new DoctorScheduleService(context, HospitalMS.Business.HospitalTime.Utc);
        await service.SetWorkingHoursAsync(doctor.Id, new([new(day.DayOfWeek, new(8, 0), new(12, 0))]));
        var start = day.ToDateTime(new TimeOnly(9, 0), DateTimeKind.Utc);
        await service.AddTimeOffAsync(doctor.Id, doctor.Id, new(start, start.AddHours(1), "Meeting"));

        Assert.Equal("Meeting", Assert.Single((await service.GetAsync(doctor.Id))!.TimeOff).Reason);
        Assert.Equal([start.AddHours(-1), start.AddHours(1), start.AddHours(2)],
            Assert.Single((await service.GetAvailabilityAsync(doctor.Id, day, 1, 60))!.Days).FreeFromUtc);
    }

    [PostgresFact]
    public async Task SimultaneousRequests_LeaveOneWaiting()
    {
        var account = await AddAsync(TestFixtures.CreateUser(role: UserRoles.Patient));
        var sent = await CountSuccessesAsync(6, (context, _) =>
            new PatientLinkService(context).SubmitAsync(account.Id, new("Jane", "Doe", new DateTime(1990, 1, 1), "077")));
        Assert.Equal(1, sent);
    }

    [PostgresFact]
    public async Task SimultaneousApprovals_LinkARecordToOneAccount()
    {
        var clerk = await AddAsync(TestFixtures.CreateUser(role: UserRoles.Receptionist));
        var record = await AddAsync(TestFixtures.CreatePatient());
        var requests = new List<Guid>();
        for (var i = 0; i < 6; i++)
        {
            var account = await AddAsync(TestFixtures.CreateUser(role: UserRoles.Patient));
            var request = new PatientLinkRequest
            {
                UserId = account.Id, FirstName = "Jane", LastName = "Doe", DateOfBirth = record.DateOfBirth, PhoneNumber = "077"
            };
            requests.Add((await AddAsync(request)).Id);
        }

        var approved = await CountSuccessesAsync(6, (context, i) =>
            new PatientLinkService(context).ApproveAsync(requests[i], clerk.Id, new ApprovePatientLinkRequest(record.Id, null, true)));

        Assert.Equal(1, approved);
        await using var check = _database.CreateContext();
        Assert.Equal(1, await check.Users.CountAsync(u => u.LinkedPatientId == record.Id));
        Assert.Equal(5, await check.PatientLinkRequests.CountAsync(r => r.Status == PatientLinkStatus.Pending));
    }

    [PostgresFact]
    public async Task ApproveAndReject_AtTheSameMoment_LeaveOneDecision()
    {
        var clerk = await AddAsync(TestFixtures.CreateUser(role: UserRoles.Receptionist));
        var record = await AddAsync(TestFixtures.CreatePatient());
        var account = await AddAsync(TestFixtures.CreateUser(role: UserRoles.Patient));
        await using var first = _database.CreateContext();
        await new PatientLinkService(first).SubmitAsync(account.Id, new("Jane", "Doe", record.DateOfBirth, "077"));
        var id = (await first.PatientLinkRequests.SingleAsync()).Id; // now also loaded in "first"

        await using var second = _database.CreateContext();
        await new PatientLinkService(second).RejectAsync(id, clerk.Id, "No document.");

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() =>
            new PatientLinkService(first).ApproveAsync(id, clerk.Id, new ApprovePatientLinkRequest(record.Id, null, true)));
        await using var check = _database.CreateContext();
        Assert.Null((await check.Users.SingleAsync(u => u.Id == account.Id)).LinkedPatientId);
    }
}
