using HospitalMS.Business.Models;
using HospitalMS.Business.Repositories;
using HospitalMS.Business.Services;
using HospitalMS.Common.Constants;
using HospitalMS.Data.Extensions;
using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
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

        // Once someone has corrected the data, the next start adds the rule.
        await context.Users.Where(u => u.Id == second.Id).ExecuteUpdateAsync(u => u.SetProperty(x => x.LinkedPatientId, (Guid?)null));
        await StartAsync();
        Assert.Contains(await DescribeAsync(context), line => line.Contains(LinkIndex));
    }

    [PostgresFact]
    public async Task Migrations_BuildWhatTheModelSays()
    {
        var fromModel = new PostgresDatabase();
        await fromModel.InitializeAsync();
        try
        {
            await using var expected = fromModel.CreateContext();
            await expected.Database.EnsureCreatedAsync();
            await using var actual = _database.CreateContext();
            Assert.Equal(await DescribeAsync(expected), await DescribeAsync(actual));
        }
        finally { await fromModel.DisposeAsync(); }
    }

    [PostgresFact]
    public async Task NewPatients_GetDifferentNumbers_AtTheSameMoment_AndSkipTypedOnes()
    {
        await AddAsync(TestFixtures.CreatePatient(medicalRecordNumber: "mrn-000003"));
        Assert.Equal(6, await CountSuccessesAsync(6, (context, i) =>
            new PatientService(new EfRepository<Patient>(context), context).CreateAsync(new(null, $"P{i}", "Doe", new DateTime(1990, 1, 1), "p@example.test"))));

        await using var check = _database.CreateContext();
        Assert.Equal(["MRN-000001", "MRN-000002", "MRN-000004", "MRN-000005", "MRN-000006", "MRN-000007"],
            await check.Patients.Where(p => p.MedicalRecordNumber.StartsWith("MRN-")).Select(p => p.MedicalRecordNumber).OrderBy(n => n).ToListAsync());
    }

    [PostgresFact]
    public async Task PatientNumbers_FollowThoseTypedInBeforeTheUpdate()
    {
        await using var context = _database.CreateContext();
        await context.GetService<IMigrator>().MigrateAsync("PaymentCurrencies");
        foreach (var number in new[] { "MRN-000041", "mrn-7", "MRN-2026-001", "A-99" }) await AddAsync(TestFixtures.CreatePatient(medicalRecordNumber: number));
        await context.Database.MigrateAsync();
        Assert.Equal("MRN-000042", await context.NextPatientNumberAsync(default));
    }

    /// <summary>Production, as earlier releases left it: other names in the history, and possibly some tables missing.</summary>
    [PostgresFact]
    public async Task AnOlderInstallation_CatchesUp_AndKeepsItsData()
    {
        var account = await AddLinkedPatientAsync();
        await using var context = _database.CreateContext();
        var complete = await DescribeAsync(context);
        await context.GetService<IMigrator>().MigrateAsync("AddForeignKeyIndexes"); // later migrations came long after such a database
        await context.Database.ExecuteSqlRawAsync("""
            DELETE FROM "__EFMigrationsHistory";
            INSERT INTO "__EFMigrationsHistory" VALUES ('20260607000000_RemoveMultiTenancy', '10.0.8'), ('20261229100000_AddVisitCharges', '10.0.16');
            DROP TABLE "MedicationDoses", "MedicationSchedules", "AdmissionNotes", "Admissions";
            ALTER TABLE "LabOrders" DROP COLUMN "ReviewedAtUtc";
            DROP INDEX "IX_Prescriptions_MedicationId", "IX_BedAllocations_EncounterId";
            """);

        await Task.WhenAll(StartAsync(), StartAsync());

        Assert.Equal(complete, await DescribeAsync(context));
        Assert.Equal(account.LinkedPatientId, (await context.Users.SingleAsync(u => u.Id == account.Id)).LinkedPatientId);
        Assert.Empty(await context.Database.GetPendingMigrationsAsync());
        Assert.Contains("20260607000000_RemoveMultiTenancy", await context.Database.GetAppliedMigrationsAsync());
    }

    /// <summary>Columns, constraints and indexes, sorted. Column defaults are left out: see BaselineNames.</summary>
    private static async Task<List<string>> DescribeAsync(HospitalDbContext context) => (await context.Database.SqlQueryRaw<string>("""
        SELECT table_name || '.' || column_name || ' ' || udt_name || ' ' || is_nullable || ' '
               || coalesce(character_maximum_length, numeric_precision, 0) || ',' || coalesce(numeric_scale, 0) AS "Value"
        FROM information_schema.columns WHERE table_schema = 'public' AND table_name <> '__EFMigrationsHistory'
        UNION ALL
        SELECT conrelid::regclass || ' ' || conname || ' ' || pg_get_constraintdef(oid)
        FROM pg_constraint WHERE connamespace = 'public'::regnamespace AND conrelid::regclass::text <> '"__EFMigrationsHistory"'
        UNION ALL
        SELECT indexdef FROM pg_indexes WHERE schemaname = 'public' AND tablename <> '__EFMigrationsHistory'
        """).ToListAsync()).Order(StringComparer.Ordinal).ToList();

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
            new PatientLinkService(context).ApproveAsync(requests[i], clerk.Id, new ApprovePatientLinkRequest(record.Id, false, true)));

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
            new PatientLinkService(first).ApproveAsync(id, clerk.Id, new ApprovePatientLinkRequest(record.Id, false, true)));
        await using var check = _database.CreateContext();
        Assert.Null((await check.Users.SingleAsync(u => u.Id == account.Id)).LinkedPatientId);
    }
}
