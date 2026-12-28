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
        if (PostgresDatabase.Server is null) return;
        await StartAsync();
        await AddAsync(TestUser.Admin.ToAccount());
    }

    public Task DisposeAsync() => _database.DisposeAsync();

    /// <summary>What the API does with the database every time it starts.</summary>
    private async Task StartAsync()
    {
        await using var services = new ServiceCollection().AddLogging()
            .AddScoped(_ => _database.CreateContext()).BuildServiceProvider();
        await services.InitializeHospitalDatabaseAsync();
    }

    [PostgresFact]
    public async Task TheAppsCanStartTogether_OnADatabaseWithoutTables()
    {
        await using (var context = _database.CreateContext())
            await context.Database.ExecuteSqlRawAsync("DROP SCHEMA public CASCADE; CREATE SCHEMA public;");

        await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Task.Run(StartAsync)));
        await AddAsync(TestUser.Admin.ToAccount());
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
            TestServices.Portal(context).BookAppointmentAsync(patients[i].Id, new(doctor.Id, time)));

        Assert.Equal(1, booked);
        await using var check = _database.CreateContext();
        Assert.Equal(1, await check.Appointments.CountAsync());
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
